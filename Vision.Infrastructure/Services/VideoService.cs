using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Security;
using Vision.Domain.Entities;
using Vision.Domain.Enums;
using Vision.Infrastructure.Data;
using Vision.Infrastructure.Security;

namespace Vision.Infrastructure.Services;

// Module video : import (consentement obligatoire), marqueurs, decoupe,
// meilleur moment, conversion et suppression. Chaque operation exige
// Permission.UploadVideos et respecte la portee par poste du joueur.
public sealed class VideoService : IVideoService
{
    public const long DefaultMaxBytes = 2L * 1024 * 1024 * 1024; // 2 Go
    public const string MaxSizeSettingKey = "video.maxSizeBytes";

    private static readonly HashSet<string> AllowedExtensions =
        new(StringComparer.OrdinalIgnoreCase) { ".mp4", ".mov", ".avi", ".mkv" };

    private readonly IDbContextFactory<VisionDbContext> _factory;
    private readonly ICurrentUserContext _user;
    private readonly IFfmpegService _ffmpeg;
    private readonly IAuditLogService _audit;
    private readonly IAppSettingService _appSettings;
    private readonly string _root;

    public VideoService(IDbContextFactory<VisionDbContext> factory, ICurrentUserContext user,
        IFfmpegService ffmpeg, IAuditLogService audit, IAppSettingService appSettings, string? mediaRoot = null)
    {
        _factory = factory;
        _user = user;
        _ffmpeg = ffmpeg;
        _audit = audit;
        _appSettings = appSettings;
        _root = MediaPathGuard.Root(mediaRoot);
    }

    public async Task<IReadOnlyList<VideoListItem>> ListForPlayerAsync(Guid playerId,
        CancellationToken cancellationToken = default)
    {
        // Le joueur ne voit que ses clips marques visibles, sans UploadVideos
        if (_user.Role == UserRole.Player)
            AccessGuard.EnsureAuthenticated(_user);
        else
            EnsureVideoAccess();
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var player = await db.Players.AsNoTracking().FirstOrDefaultAsync(p => p.Id == playerId, cancellationToken)
                     ?? throw new InvalidOperationException("Joueur introuvable.");
        AccessGuard.EnsureCanViewPlayer(_user, player);
        var query = db.VideoClips.AsNoTracking().Where(c => c.PlayerId == playerId);
        if (_user.Role == UserRole.Player)
            query = query.Where(c => c.VisibleToPlayer);
        return await ToItemsAsync(db, query, cancellationToken);
    }

    public async Task<IReadOnlyList<VideoListItem>> ListAllAsync(CancellationToken cancellationToken = default)
    {
        EnsureVideoAccess();
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var visibleIds = await AccessGuard.FilterPlayers(db.Players.AsNoTracking(), _user)
            .Select(p => p.Id).ToListAsync(cancellationToken);
        return await ToItemsAsync(db,
            db.VideoClips.AsNoTracking().Where(c => visibleIds.Contains(c.PlayerId)), cancellationToken);
    }

    public async Task<VideoListItem?> GetAsync(Guid clipId, CancellationToken cancellationToken = default)
    {
        if (_user.Role == UserRole.Player)
            AccessGuard.EnsureAuthenticated(_user);
        else
            EnsureVideoAccess();
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var clip = await db.VideoClips.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == clipId, cancellationToken);
        if (clip == null) return null;
        var player = await db.Players.AsNoTracking().FirstAsync(p => p.Id == clip.PlayerId, cancellationToken);
        AccessGuard.EnsureCanViewPlayer(_user, player);
        EnsureVisibleToPlayer(clip);
        var markerCount = await db.VideoMarkers.CountAsync(m => m.ClipId == clipId, cancellationToken);
        return ToListItem(clip, player.FullName, markerCount);
    }

    public async Task<IReadOnlyList<VideoMarkerInfo>> GetMarkersAsync(Guid clipId,
        CancellationToken cancellationToken = default)
    {
        if (_user.Role == UserRole.Player)
        {
            AccessGuard.EnsureAuthenticated(_user);
            await using var playerDb = await _factory.CreateDbContextAsync(cancellationToken);
            var visibleClip = await LoadClipAsync(playerDb, clipId, cancellationToken);
            EnsureVisibleToPlayer(visibleClip);
            return await playerDb.VideoMarkers.AsNoTracking()
                .Where(m => m.ClipId == clipId)
                .OrderBy(m => m.TimeSec)
                .Select(m => new VideoMarkerInfo(m.Id, m.ClipId, m.TimeSec, m.Type, m.Note))
                .ToListAsync(cancellationToken);
        }

        EnsureVideoAccess();
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        await LoadClipAsync(db, clipId, cancellationToken);
        return await db.VideoMarkers.AsNoTracking()
            .Where(m => m.ClipId == clipId)
            .OrderBy(m => m.TimeSec)
            .Select(m => new VideoMarkerInfo(m.Id, m.ClipId, m.TimeSec, m.Type, m.Note))
            .ToListAsync(cancellationToken);
    }

    public async Task<Guid> ImportAsync(ImportVideoRequest request, IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        EnsureVideoAccess();
        if (!request.ConsentConfirmed)
            throw new InvalidOperationException(
                "Consentement non confirmé : l'import de la vidéo est refusé.");

        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var player = await db.Players.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == request.PlayerId, cancellationToken)
            ?? throw new InvalidOperationException("Joueur introuvable.");
        AccessGuard.EnsureCanViewPlayer(_user, player);

        if (player.Age(DateTime.Today) < 18 && string.IsNullOrWhiteSpace(request.ConsentNote))
            throw new InvalidOperationException(
                "Joueur mineur : la note de consentement est obligatoire (qui a consenti : le joueur ou le tuteur légal).");

        var extension = Path.GetExtension(request.SourcePath).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension))
            throw new InvalidOperationException(
                $"Extension « {extension} » non prise en charge. Extensions autorisées : mp4, mov, avi, mkv.");

        if (!File.Exists(request.SourcePath))
            throw new InvalidOperationException("Le fichier vidéo sélectionné est introuvable.");

        var info = new FileInfo(request.SourcePath);
        var maxBytes = await GetMaxBytesAsync(cancellationToken);
        if (info.Length > maxBytes)
            throw new InvalidOperationException(
                $"Fichier trop volumineux ({info.Length / (1024d * 1024 * 1024):0.00} Go). " +
                $"Taille maximale autorisée : {maxBytes / (1024d * 1024 * 1024):0.00} Go.");

        var clipId = Guid.NewGuid();
        var folder = MediaPathGuard.EnsureInsideRoot(
            MediaPathGuard.VideoFolder(_root, player.Id), _root);
        var destination = MediaPathGuard.EnsureInsideRoot(
            Path.Combine(folder, clipId + extension), _root);
        Directory.CreateDirectory(folder);

        try
        {
            await CopyWithProgressAsync(request.SourcePath, destination, progress, cancellationToken);
        }
        catch
        {
            TryDeleteFile(destination);
            throw;
        }

        var duration = 0.0;
        string? thumbnail = null;
        try
        {
            duration = await _ffmpeg.GetDurationAsync(destination, cancellationToken) ?? 0;
            var thumbPath = MediaPathGuard.EnsureInsideRoot(
                Path.Combine(MediaPathGuard.ThumbnailFolder(_root), clipId + ".jpg"), _root);
            Directory.CreateDirectory(Path.GetDirectoryName(thumbPath)!);
            await _ffmpeg.CreateThumbnailAsync(destination, thumbPath,
                duration > 2 ? 1.0 : Math.Max(0, duration / 2), cancellationToken);
            if (File.Exists(thumbPath)) thumbnail = thumbPath;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            TryDeleteFile(destination);
            throw;
        }
        catch
        {
            // Miniature et duree sont indicatives : l'import reste possible sans FFmpeg
            duration = 0;
            thumbnail = null;
        }

        var clip = new VideoClip
        {
            Id = clipId,
            PlayerId = player.Id,
            Title = string.IsNullOrWhiteSpace(request.Title)
                ? Path.GetFileNameWithoutExtension(request.SourcePath)
                : request.Title.Trim(),
            FilePath = destination,
            ThumbnailPath = thumbnail,
            DurationSec = duration,
            RecordedAt = request.RecordedAt,
            Source = VideoSource.Import,
            UploadedById = _user.UserId,
            ConsentConfirmed = true,
            ConsentNote = string.IsNullOrWhiteSpace(request.ConsentNote) ? null : request.ConsentNote.Trim(),
            CreatedAt = DateTime.UtcNow
        };
        db.VideoClips.Add(clip);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            TryDeleteFile(destination);
            if (thumbnail != null) TryDeleteFile(thumbnail);
            throw;
        }

        progress?.Report(100);
        await _audit.LogAsync(_user.UserId, "ImportVideo", "VideoClip", clipId.ToString());
        return clipId;
    }

    public async Task<Guid> CutAsync(Guid clipId, double startSec, double endSec, string? title = null,
        IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        EnsureVideoAccess();
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var clip = await LoadClipAsync(db, clipId, cancellationToken);

        if (startSec < 0 || endSec <= startSec)
            throw new InvalidOperationException("La fin du clip doit être après le début.");
        if (clip.DurationSec > 0 && endSec > clip.DurationSec + 0.5)
            throw new InvalidOperationException("La fin dépasse la durée du clip.");

        var extension = Path.GetExtension(clip.FilePath);
        if (string.IsNullOrWhiteSpace(extension)) extension = ".mp4";
        var newId = Guid.NewGuid();
        var destination = MediaPathGuard.EnsureInsideRoot(
            Path.Combine(MediaPathGuard.VideoFolder(_root, clip.PlayerId), newId + extension.ToLowerInvariant()), _root);
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);

        try
        {
            await _ffmpeg.CutAsync(clip.FilePath, destination, startSec, endSec, progress, cancellationToken);
        }
        catch
        {
            TryDeleteFile(destination);
            throw;
        }

        string? thumbnail = null;
        try
        {
            var thumbPath = MediaPathGuard.EnsureInsideRoot(
                Path.Combine(MediaPathGuard.ThumbnailFolder(_root), newId + ".jpg"), _root);
            Directory.CreateDirectory(Path.GetDirectoryName(thumbPath)!);
            await _ffmpeg.CreateThumbnailAsync(destination, thumbPath, 1.0, cancellationToken);
            if (File.Exists(thumbPath)) thumbnail = thumbPath;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch { /* miniature facultative */ }

        var cut = new VideoClip
        {
            Id = newId,
            PlayerId = clip.PlayerId,
            Title = string.IsNullOrWhiteSpace(title) ? $"{clip.Title} (extrait)" : title.Trim(),
            FilePath = destination,
            ThumbnailPath = thumbnail,
            DurationSec = endSec - startSec,
            RecordedAt = clip.RecordedAt,
            Source = VideoSource.Cut,
            UploadedById = _user.UserId,
            ConsentConfirmed = clip.ConsentConfirmed,
            ConsentNote = clip.ConsentNote,
            ParentClipId = clip.Id,
            CreatedAt = DateTime.UtcNow
        };
        db.VideoClips.Add(cut);
        try { await db.SaveChangesAsync(cancellationToken); }
        catch { TryDeleteFile(destination); throw; }

        progress?.Report(100);
        await _audit.LogAsync(_user.UserId, "CutVideo", "VideoClip", newId.ToString());
        return newId;
    }

    public async Task ConvertToMp4Async(Guid clipId, IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        EnsureVideoAccess();
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var clip = await LoadClipAsync(db, clipId, cancellationToken);
        if (Path.GetExtension(clip.FilePath).Equals(".mp4", StringComparison.OrdinalIgnoreCase))
            return; // deja au format du lecteur

        var folder = MediaPathGuard.VideoFolder(_root, clip.PlayerId);
        var temporary = MediaPathGuard.EnsureInsideRoot(
            Path.Combine(folder, clip.Id + ".converting.mp4"), _root);
        var destination = MediaPathGuard.EnsureInsideRoot(
            Path.Combine(folder, clip.Id + ".mp4"), _root);

        try
        {
            await _ffmpeg.ConvertToMp4Async(clip.FilePath, temporary, progress, cancellationToken);
        }
        catch
        {
            TryDeleteFile(temporary);
            throw;
        }

        TryDeleteFile(clip.FilePath);
        if (clip.ThumbnailPath != null) TryDeleteFile(clip.ThumbnailPath);
        File.Move(temporary, destination, overwrite: true);
        clip.FilePath = destination;
        clip.ThumbnailPath = null;
        try { clip.DurationSec = await _ffmpeg.GetDurationAsync(destination, cancellationToken) ?? clip.DurationSec; }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch { /* duree conservee */ }
        try
        {
            var thumbPath = MediaPathGuard.EnsureInsideRoot(
                Path.Combine(MediaPathGuard.ThumbnailFolder(_root), clip.Id + ".jpg"), _root);
            Directory.CreateDirectory(Path.GetDirectoryName(thumbPath)!);
            await _ffmpeg.CreateThumbnailAsync(destination, thumbPath,
                clip.DurationSec > 2 ? 1.0 : Math.Max(0, clip.DurationSec / 2), cancellationToken);
            if (File.Exists(thumbPath)) clip.ThumbnailPath = thumbPath;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch { /* miniature facultative */ }

        await db.SaveChangesAsync(cancellationToken);
        progress?.Report(100);
        await _audit.LogAsync(_user.UserId, "ConvertVideoMp4", "VideoClip", clip.Id.ToString());
    }

    public async Task SetBestMomentAsync(Guid clipId, bool isBest, CancellationToken cancellationToken = default)
    {
        EnsureVideoAccess();
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var clip = await LoadClipAsync(db, clipId, cancellationToken);
        clip.IsBestMoment = isBest;
        await db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync(_user.UserId, isBest ? "MarkBestMoment" : "UnmarkBestMoment",
            "VideoClip", clipId.ToString());
    }

    public async Task SetVisibleToPlayerAsync(Guid clipId, bool visible,
        CancellationToken cancellationToken = default)
    {
        EnsureVideoAccess();
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var clip = await LoadClipAsync(db, clipId, cancellationToken);
        clip.VisibleToPlayer = visible;
        await db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync(_user.UserId, visible ? "ShowClipToPlayer" : "HideClipFromPlayer",
            "VideoClip", clipId.ToString());
    }

    public async Task DeleteAsync(Guid clipId, CancellationToken cancellationToken = default)
    {
        EnsureVideoAccess();
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var clip = await LoadClipAsync(db, clipId, cancellationToken);

        // Fichiers supprimes seulement s'ils restent sous le dossier media
        if (MediaPathGuard.IsInsideRoot(clip.FilePath, _root)) TryDeleteFile(clip.FilePath);
        if (!string.IsNullOrWhiteSpace(clip.ThumbnailPath) &&
            MediaPathGuard.IsInsideRoot(clip.ThumbnailPath, _root))
            TryDeleteFile(clip.ThumbnailPath);

        db.VideoClips.Remove(clip); // les marqueurs suivent en cascade
        await db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync(_user.UserId, "DeleteVideo", "VideoClip", clipId.ToString());
    }

    public async Task<Guid> AddMarkerAsync(Guid clipId, double timeSec, VideoMarkerType type,
        string? note = null, CancellationToken cancellationToken = default)
    {
        EnsureVideoAccess();
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var clip = await LoadClipAsync(db, clipId, cancellationToken);
        ValidateMarker(clip, timeSec, type);

        var marker = new VideoMarker
        {
            ClipId = clip.Id,
            TimeSec = timeSec,
            Type = type,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
            CreatedById = _user.UserId,
            CreatedAt = DateTime.UtcNow
        };
        db.VideoMarkers.Add(marker);
        await db.SaveChangesAsync(cancellationToken);
        return marker.Id;
    }

    public async Task UpdateMarkerAsync(Guid markerId, VideoMarkerType type, string? note,
        CancellationToken cancellationToken = default)
    {
        EnsureVideoAccess();
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var marker = await LoadMarkerAsync(db, markerId, cancellationToken);
        if (!Enum.IsDefined(type))
            throw new InvalidOperationException("Type de marqueur inconnu.");
        marker.Type = type;
        marker.Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteMarkerAsync(Guid markerId, CancellationToken cancellationToken = default)
    {
        EnsureVideoAccess();
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var marker = await LoadMarkerAsync(db, markerId, cancellationToken);
        db.VideoMarkers.Remove(marker);
        await db.SaveChangesAsync(cancellationToken);
    }

    // ===== Helpers =====

    // UploadVideos est requis ; Doctor et Player n'ont pas cette permission
    // dans la matrice et sont donc refuses, comme exige.
    private void EnsureVideoAccess() =>
        AccessGuard.EnsurePermission(_user, Permission.UploadVideos);

    // Le joueur n'accede qu'a ses propres clips marques visibles
    private void EnsureVisibleToPlayer(VideoClip clip)
    {
        if (_user.Role == UserRole.Player &&
            (_user.PlayerId != clip.PlayerId || !clip.VisibleToPlayer))
            throw new UnauthorizedAccessException("Cette vidéo n'est pas visible dans votre espace.");
    }

    private async Task<VideoClip> LoadClipAsync(VisionDbContext db, Guid clipId,
        CancellationToken cancellationToken)
    {
        var clip = await db.VideoClips.Include(c => c.Player)
            .FirstOrDefaultAsync(c => c.Id == clipId, cancellationToken)
            ?? throw new InvalidOperationException("Clip vidéo introuvable.");
        AccessGuard.EnsureCanViewPlayer(_user, clip.Player!);
        return clip;
    }

    private async Task<VideoMarker> LoadMarkerAsync(VisionDbContext db, Guid markerId,
        CancellationToken cancellationToken)
    {
        var marker = await db.VideoMarkers.Include(m => m.Clip).ThenInclude(c => c!.Player)
            .FirstOrDefaultAsync(m => m.Id == markerId, cancellationToken)
            ?? throw new InvalidOperationException("Marqueur introuvable.");
        AccessGuard.EnsureCanViewPlayer(_user, marker.Clip!.Player!);
        return marker;
    }

    private static void ValidateMarker(VideoClip clip, double timeSec, VideoMarkerType type)
    {
        if (!Enum.IsDefined(type))
            throw new InvalidOperationException("Type de marqueur inconnu.");
        if (timeSec < 0)
            throw new InvalidOperationException("La position du marqueur ne peut pas être négative.");
        if (clip.DurationSec > 0 && timeSec > clip.DurationSec + 0.5)
            throw new InvalidOperationException("La position dépasse la durée du clip.");
    }

    // Projection en memoire : les volumes de clips par joueur restent faibles
    // et cela evite les limites de traduction EF sur les navigations nullable.
    private static async Task<IReadOnlyList<VideoListItem>> ToItemsAsync(VisionDbContext db,
        IQueryable<VideoClip> query, CancellationToken cancellationToken)
    {
        var clips = await query.Include(c => c.Player)
            .OrderByDescending(c => c.RecordedAt)
            .ToListAsync(cancellationToken);
        if (clips.Count == 0) return [];

        var ids = clips.Select(c => c.Id).ToList();
        var counts = await db.VideoMarkers.AsNoTracking()
            .Where(m => ids.Contains(m.ClipId))
            .GroupBy(m => m.ClipId)
            .Select(g => new { ClipId = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);
        var countById = counts.ToDictionary(x => x.ClipId, x => x.Count);

        return clips.Select(c => ToListItem(c, c.Player?.FullName ?? "",
            countById.GetValueOrDefault(c.Id))).ToList();
    }

    private static VideoListItem ToListItem(VideoClip clip, string playerName, int markerCount) => new(
        clip.Id, clip.PlayerId, playerName, clip.Title, clip.FilePath, clip.ThumbnailPath,
        clip.DurationSec, clip.RecordedAt, clip.Source, clip.IsBestMoment, markerCount, clip.VisibleToPlayer);

    private async Task<long> GetMaxBytesAsync(CancellationToken cancellationToken)
    {
        try
        {
            var raw = await _appSettings.GetAsync(_user.UserId, MaxSizeSettingKey, cancellationToken);
            return long.TryParse(raw, out var value) && value > 0 ? value : DefaultMaxBytes;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch { return DefaultMaxBytes; }
    }

    private static async Task CopyWithProgressAsync(string source, string destination,
        IProgress<double>? progress, CancellationToken cancellationToken)
    {
        await using var input = new FileStream(source, FileMode.Open, FileAccess.Read,
            FileShare.Read, 81920, useAsync: true);
        await using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write,
            FileShare.None, 81920, useAsync: true);
        var buffer = new byte[81920];
        long totalRead = 0;
        int read;
        while ((read = await input.ReadAsync(buffer, cancellationToken)) > 0)
        {
            await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            totalRead += read;
            if (input.Length > 0)
                progress?.Report(Math.Clamp(totalRead * 100.0 / input.Length, 0, 100));
        }
    }

    private static void TryDeleteFile(string? path)
    {
        try { if (!string.IsNullOrWhiteSpace(path) && File.Exists(path)) File.Delete(path); }
        catch { /* nettoyage au mieux : la suppression en base reste prioritaire */ }
    }
}
