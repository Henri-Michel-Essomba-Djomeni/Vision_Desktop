using System.Globalization;
using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Promotion;
using Vision.Application.Scoring;
using Vision.Application.Security;
using Vision.Domain.Entities;
using Vision.Domain.Enums;
using Vision.Infrastructure.Data;
using Vision.Infrastructure.Security;

namespace Vision.Infrastructure.Services;

// Promotion d'un joueur : pack de fichiers ou vitrine HTML autonome,
// toujours sous le dossier promotion, avec consentement verifie et
// permission PublishSocial + portee par poste appliquees ici.
public sealed class PromotionService : IPromotionService
{
    private readonly IDbContextFactory<VisionDbContext> _factory;
    private readonly ICurrentUserContext _user;
    private readonly IPlayerService _players;
    private readonly IAiClientFactory _aiFactory;
    private readonly DemoAiClient _demoAi;
    private readonly IAppSettingService _appSettings;
    private readonly IAuditLogService _audit;
    private readonly IYouTubeAuthService _youtubeAuth;
    private readonly IYouTubeUploadService _youtubeUpload;
    private readonly string _root;

    public PromotionService(IDbContextFactory<VisionDbContext> factory, ICurrentUserContext user,
        IPlayerService players, IAiClientFactory aiFactory, DemoAiClient demoAi,
        IAppSettingService appSettings, IAuditLogService audit, IYouTubeAuthService youtubeAuth,
        IYouTubeUploadService youtubeUpload, string? promotionRoot = null)
    {
        _factory = factory;
        _user = user;
        _players = players;
        _aiFactory = aiFactory;
        _demoAi = demoAi;
        _appSettings = appSettings;
        _audit = audit;
        _youtubeAuth = youtubeAuth;
        _youtubeUpload = youtubeUpload;
        _root = promotionRoot ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vision", "promotion");
    }

    public async Task<IReadOnlyList<PromotionClipCandidate>> ListCandidateClipsAsync(Guid playerId,
        CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsurePermission(_user, Permission.PublishSocial);
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var player = await db.Players.AsNoTracking().FirstOrDefaultAsync(p => p.Id == playerId, cancellationToken)
                     ?? throw new InvalidOperationException("Joueur introuvable.");
        AccessGuard.EnsureCanViewPlayer(_user, player);

        var clips = await db.VideoClips.AsNoTracking().Where(c => c.PlayerId == playerId)
            .OrderByDescending(c => c.RecordedAt).ToListAsync(cancellationToken);
        if (clips.Count == 0) return [];

        var positiveCounts = await CountPositiveMarkersAsync(db, clips.Select(c => c.Id).ToList(), cancellationToken);
        var candidates = clips.Select(c => new BestMomentCandidate(
            c.Id, c.IsBestMoment, positiveCounts.GetValueOrDefault(c.Id), c.RecordedAt)).ToList();
        var suggested = BestMomentSelector.Select(candidates).ToHashSet();

        return clips.Select(c => new PromotionClipCandidate(
            c.Id, c.Title, c.ThumbnailPath, c.DurationSec, c.RecordedAt, c.IsBestMoment,
            positiveCounts.GetValueOrDefault(c.Id), suggested.Contains(c.Id))).ToList();
    }

    public async Task<string> BuildCaptionAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsurePermission(_user, Permission.PublishSocial);
        var data = await BuildPlayerDataAsync(playerId, cancellationToken);
        return PromotionContentBuilder.CaptionWithHashtags(data);
    }

    public async Task<string> ImproveCaptionAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsurePermission(_user, Permission.PublishSocial);
        var data = await BuildPlayerDataAsync(playerId, cancellationToken);

        // Seuls poste, age et points forts partent vers le modele : jamais le nom
        var demo = await _appSettings.GetAsync(_user.UserId, AiSettingKeys.DemoMode, cancellationToken) == "true";
        AiProviderSelection? selection = null;
        if (!demo)
        {
            selection = await _aiFactory.ResolveAsync(cancellationToken)
                        ?? throw new InvalidOperationException(
                            "Assistant IA non configuré : renseignez une clé API dans Paramètres > Intégrations.");
            if (!await _aiFactory.PrivacyAcceptedAsync(selection.Provider, cancellationToken))
                throw new InvalidOperationException(
                    "Avis de confidentialité non accepté : l'envoi de données à un service d'IA tiers requiert votre accord.");
        }
        var strengths = string.Join(", ", data.TopStrengths.Select(s => $"{s.Label} {s.Value}"));
        var userText =
            $"Écris une légende de promotion courte et sobre, en français, pour un joueur de football.\n" +
            $"Poste : {data.PositionLabel}. Âge : {data.AgeYears} ans. Style de jeu : {data.StyleLabel}.\n" +
            $"Points forts : {strengths}.\n" +
            "Ne donne aucun nom, aucune statistique inventée, aucune donnée de santé ou de contrat. " +
            "Réponds uniquement avec le texte de la légende, sans guillemets.";

        var model = await _aiFactory.GetModelAsync(selection?.Provider ?? AiProvider.Anthropic, cancellationToken);
        var improved = demo
            ? PromotionContentBuilder.BuildCaption(data)
            : await SendWithFallbackAsync(selection!, model, userText, cancellationToken);

        var body = improved.Trim();
        if (string.IsNullOrWhiteSpace(body)) body = PromotionContentBuilder.BuildCaption(data);
        return $"{data.FirstName} {data.LastName} — {data.PositionLabel}\n{body}\n\n{PromotionContentBuilder.BuildHashtags(data)}";
    }

    public async Task<PromotionResult> GenerateAsync(PromotionGenerateRequest request,
        IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsurePermission(_user, Permission.PublishSocial);
        var isYouTube = request.Platform == SocialPlatform.YouTube;
        if (isYouTube && !await _youtubeAuth.IsConnectedAsync(cancellationToken))
            throw new InvalidOperationException(
                "YouTube n'est pas connecté : connectez un canal dans Paramètres > Intégrations.");

        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var player = await db.Players.Include(p => p.CurrentClub)
            .FirstOrDefaultAsync(p => p.Id == request.PlayerId, cancellationToken)
            ?? throw new InvalidOperationException("Joueur introuvable.");
        AccessGuard.EnsureCanViewPlayer(_user, player);

        if (request.ClipIds.Count == 0)
            PromotionGuard.Ensure(new PromotionGuard.Input(false, false, false, null, request.PublicationAuthorized));

        var clips = new List<VideoClip>();
        foreach (var clipId in request.ClipIds.Distinct())
        {
            var clip = await db.VideoClips.AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == clipId && c.PlayerId == player.Id, cancellationToken)
                ?? throw new InvalidOperationException("Un des clips sélectionnés est introuvable pour ce joueur.");
            PromotionGuard.Ensure(new PromotionGuard.Input(
                HasClip: true,
                ConsentConfirmed: clip.ConsentConfirmed,
                IsMinor: player.Age(DateTime.Today) < 18,
                ConsentNote: clip.ConsentNote,
                PublicationAuthorized: request.PublicationAuthorized));
            clips.Add(clip);
        }

        var profile = await _players.GetProfileAsync(player.Id)
                      ?? throw new InvalidOperationException("Joueur introuvable.");
        var data = ToPromotionData(profile);
        var caption = string.IsNullOrWhiteSpace(request.Caption)
            ? PromotionContentBuilder.CaptionWithHashtags(data)
            : request.Caption.Trim();

        if (isYouTube)
            return await GenerateYouTubeAsync(db, player, clips, caption, request, progress, cancellationToken);

        var folder = CreateOutputFolder(player);
        try
        {
            Directory.CreateDirectory(folder);
            var clipsFolder = MediaPathGuard.EnsureInsideRoot(Path.Combine(folder, "clips"), _root);
            Directory.CreateDirectory(clipsFolder);

            var copied = new List<(VideoClip Clip, string FileName)>();
            for (var i = 0; i < clips.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var clip = clips[i];
                if (!File.Exists(clip.FilePath))
                    throw new InvalidOperationException($"Le fichier du clip « {clip.Title} » est introuvable sur le disque.");
                var ext = Path.GetExtension(clip.FilePath);
                var fileName = clip.Id + (string.IsNullOrWhiteSpace(ext) ? ".mp4" : ext.ToLowerInvariant());
                var dest = MediaPathGuard.EnsureInsideRoot(Path.Combine(clipsFolder, fileName), _root);
                File.Copy(clip.FilePath, dest, overwrite: false);
                copied.Add((clip, fileName));
                progress?.Report((i + 1) * 60.0 / clips.Count);
            }

            if (request.PlayerCardPng is { Length: > 0 })
                await File.WriteAllBytesAsync(Path.Combine(folder, "carte-joueur.png"), request.PlayerCardPng, cancellationToken);

            if (request.Platform == SocialPlatform.Showcase)
            {
                var html = BuildShowcaseHtml(data, copied, request.PlayerCardPng is { Length: > 0 },
                    BuildRadarSvg(profile.Attributes));
                await File.WriteAllTextAsync(Path.Combine(folder, "index.html"), html, Encoding.UTF8, cancellationToken);
            }
            else
            {
                await File.WriteAllTextAsync(Path.Combine(folder, "legende.txt"), caption, Encoding.UTF8, cancellationToken);
                await File.WriteAllTextAsync(Path.Combine(folder, "hashtags.txt"),
                    PromotionContentBuilder.BuildHashtags(data), Encoding.UTF8, cancellationToken);
                foreach (var (clip, _) in copied)
                {
                    if (!string.IsNullOrWhiteSpace(clip.ThumbnailPath) && File.Exists(clip.ThumbnailPath) &&
                        MediaPathGuard.IsInsideRoot(clip.ThumbnailPath))
                    {
                        var thumbDest = MediaPathGuard.EnsureInsideRoot(
                            Path.Combine(folder, clip.Id + ".jpg"), _root);
                        File.Copy(clip.ThumbnailPath, thumbDest, overwrite: false);
                    }
                }
            }
        }
        catch
        {
            try { if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true); } catch { /* nettoyage au mieux */ }
            throw;
        }

        progress?.Report(100);
        var post = new SocialPost
        {
            PlayerId = player.Id,
            ClipId = clips.Count == 1 ? clips[0].Id : null,
            Platform = request.Platform,
            Caption = caption,
            Status = SocialPostStatus.Ready,
            OutputPath = folder,
            CreatedById = _user.UserId,
            CreatedAt = DateTime.UtcNow
        };
        db.SocialPosts.Add(post);
        await db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync(_user.UserId,
            request.Platform == SocialPlatform.Showcase ? "GenerateShowcase" : "GeneratePromotionPack",
            "SocialPost", post.Id.ToString());

        return new PromotionResult(ToInfo(post, player.FullName), folder);
    }

    // Envoi YouTube d'un seul clip : l'URL publique est memorisee dans la publication
    private async Task<PromotionResult> GenerateYouTubeAsync(VisionDbContext db, Player player,
        IReadOnlyList<VideoClip> clips, string caption, PromotionGenerateRequest request,
        IProgress<double>? progress, CancellationToken cancellationToken)
    {
        if (clips.Count != 1)
            throw new InvalidOperationException(
                "L'envoi YouTube concerne une seule vidéo à la fois : sélectionnez un seul clip.");

        var clip = clips[0];
        var post = new SocialPost
        {
            PlayerId = player.Id,
            ClipId = clip.Id,
            Platform = SocialPlatform.YouTube,
            Caption = caption,
            Status = SocialPostStatus.Draft,
            CreatedById = _user.UserId,
            CreatedAt = DateTime.UtcNow
        };

        try
        {
            var uploaded = await _youtubeUpload.UploadAsync(
                new YouTubeUploadRequest(clip.FilePath, clip.Title, caption, request.PrivacyStatus),
                progress, cancellationToken);
            post.Status = SocialPostStatus.Published;
            post.ExternalUrl = uploaded.VideoUrl;
            db.SocialPosts.Add(post);
            await db.SaveChangesAsync(cancellationToken);
            await _audit.LogAsync(_user.UserId, "PublishYouTube", "SocialPost", post.Id.ToString());
            return new PromotionResult(ToInfo(post, player.FullName), "");
        }
        catch (OperationCanceledException)
        {
            post.Status = SocialPostStatus.Failed;
            db.SocialPosts.Add(post);
            await db.SaveChangesAsync(CancellationToken.None);
            throw;
        }
        catch (Exception ex)
        {
            post.Status = SocialPostStatus.Failed;
            db.SocialPosts.Add(post);
            await db.SaveChangesAsync(cancellationToken);
            throw new InvalidOperationException(ex.Message, ex);
        }
    }

    public async Task<IReadOnlyList<SocialPostInfo>> ListAsync(CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsurePermission(_user, Permission.PublishSocial);
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var visibleIds = await AccessGuard.FilterPlayers(db.Players.AsNoTracking(), _user)
            .Select(p => p.Id).ToListAsync(cancellationToken);
        var posts = await db.SocialPosts.AsNoTracking().Include(p => p.Player)
            .Where(p => visibleIds.Contains(p.PlayerId))
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync(cancellationToken);
        return posts.Select(p => ToInfo(p, p.Player?.FullName ?? "")).ToList();
    }

    public async Task DeleteAsync(Guid postId, CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsurePermission(_user, Permission.PublishSocial);
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var post = await db.SocialPosts.Include(p => p.Player)
            .FirstOrDefaultAsync(p => p.Id == postId, cancellationToken)
            ?? throw new InvalidOperationException("Publication introuvable.");
        AccessGuard.EnsureCanViewPlayer(_user, post.Player!);

        if (!string.IsNullOrWhiteSpace(post.OutputPath) &&
            MediaPathGuard.IsInsideRoot(post.OutputPath, _root) && Directory.Exists(post.OutputPath))
        {
            try { Directory.Delete(post.OutputPath, recursive: true); } catch { /* fichiers deja absents */ }
        }

        db.SocialPosts.Remove(post);
        await db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync(_user.UserId, "DeleteSocialPost", "SocialPost", postId.ToString());
    }

    // ===== Helpers =====

    private async Task<string> SendWithFallbackAsync(AiProviderSelection selection, string model,
        string userText, CancellationToken cancellationToken)
    {
        const string system =
            "Tu es un assistant de rédaction pour un club de football. Ton sobre, factuel, en français.";
        try
        {
            return await selection.Client.SendAsync(
                new AiRequest(model, system, userText, [], MaxTokens: 500), cancellationToken);
        }
        catch (AiApiException ex) when (ex.Retryable && selection.FallbackClient != null)
        {
            var fallbackModel = await _aiFactory.GetModelAsync(selection.FallbackProvider!.Value, cancellationToken);
            return await selection.FallbackClient.SendAsync(
                new AiRequest(fallbackModel, system, userText, [], MaxTokens: 500), cancellationToken);
        }
    }

    private async Task<PromotionPlayerData> BuildPlayerDataAsync(Guid playerId, CancellationToken cancellationToken)
    {
        var profile = await _players.GetProfileAsync(playerId)
                      ?? throw new InvalidOperationException("Joueur introuvable.");
        return ToPromotionData(profile);
    }

    private static PromotionPlayerData ToPromotionData(PlayerProfileData profile)
    {
        var p = profile.Player;
        return new PromotionPlayerData(
            p.FirstName,
            p.LastName,
            Labels.Position(p.PrimaryPosition),
            p.Age(DateTime.Today),
            profile.ClubName,
            profile.Score.Strengths.Take(3)
                .Select(s => (Labels.Attribute(s.Attribute), (int)Math.Round(s.Value))).ToList(),
            profile.Score.Archetype);
    }

    private string CreateOutputFolder(Player player)
    {
        var slug = Slug($"{player.LastName}-{player.FirstName}");
        var stamp = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var baseName = $"{slug}-{stamp}";
        var candidate = MediaPathGuard.EnsureInsideRoot(Path.Combine(_root, baseName), _root);
        var suffix = 2;
        while (Directory.Exists(candidate) || File.Exists(candidate))
        {
            candidate = MediaPathGuard.EnsureInsideRoot(Path.Combine(_root, $"{baseName}-{suffix++}"), _root);
        }
        return candidate;
    }

    private static string Slug(string text)
    {
        var normalized = text.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder();
        var lastWasDash = true;
        foreach (var c in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(c))
            {
                builder.Append(char.ToLowerInvariant(c));
                lastWasDash = false;
            }
            else if (!lastWasDash)
            {
                builder.Append('-');
                lastWasDash = true;
            }
        }
        return builder.ToString().Trim('-');
    }

    private static async Task<Dictionary<Guid, int>> CountPositiveMarkersAsync(VisionDbContext db,
        IReadOnlyList<Guid> clipIds, CancellationToken cancellationToken)
    {
        var positiveTypes = new[]
        {
            VideoMarkerType.Dribble, VideoMarkerType.Pass, VideoMarkerType.Shot,
            VideoMarkerType.Defense, VideoMarkerType.Goal
        };
        var rows = await db.VideoMarkers.AsNoTracking()
            .Where(m => clipIds.Contains(m.ClipId) && positiveTypes.Contains(m.Type))
            .GroupBy(m => m.ClipId)
            .Select(g => new { ClipId = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(r => r.ClipId, r => r.Count);
    }

    private static SocialPostInfo ToInfo(SocialPost post, string playerName) => new(
        post.Id, post.PlayerId, playerName, post.Platform, post.Caption, post.Status,
        post.ExternalUrl, post.OutputPath, post.CreatedAt);

    // Radar SVG autonome a partir des attributs publies (aucune ressource externe)
    private static string BuildRadarSvg(IReadOnlyDictionary<AttributeKey, double> attributes)
    {
        var axes = Enum.GetValues<AttributeKey>().Where(attributes.ContainsKey).ToList();
        if (axes.Count < 3) return "<p>Radar non disponible.</p>";

        const double cx = 140, cy = 130, radius = 88;
        string Points(double scale)
        {
            var points = new List<string>();
            for (var i = 0; i < axes.Count; i++)
            {
                var angle = -Math.PI / 2 + i * 2 * Math.PI / axes.Count;
                var value = scale >= 1 ? 1 : Math.Clamp(attributes[axes[i]] / 100.0, 0, 1) * scale;
                var r = (scale >= 1 ? 1 : value) * radius;
                points.Add($"{(cx + r * Math.Cos(angle)):F1},{(cy + r * Math.Sin(angle)):F1}");
            }
            return string.Join(" ", points);
        }

        var grid = string.Concat(new[] { 0.25, 0.5, 0.75, 1.0 }.Select(s =>
            $"<polygon points=\"{Points(s)}\" fill=\"none\" stroke=\"#2a3a5c\" stroke-width=\"1\"/>"));
        var labels = string.Concat(axes.Select((axis, i) =>
        {
            var angle = -Math.PI / 2 + i * 2 * Math.PI / axes.Count;
            var x = cx + (radius + 16) * Math.Cos(angle);
            var y = cy + (radius + 16) * Math.Sin(angle);
            return $"<text x=\"{x:F1}\" y=\"{y:F1}\" fill=\"#8a9ab8\" font-size=\"10\" text-anchor=\"middle\">{WebUtility.HtmlEncode(Labels.Attribute(axis))}</text>";
        }));

        return $"<svg viewBox=\"0 0 280 260\" width=\"280\" height=\"260\" role=\"img\" aria-label=\"Radar des attributs\">" +
               grid +
               $"<polygon points=\"{Points(0)}\" fill=\"rgba(74,222,128,0.35)\" stroke=\"#4ade80\" stroke-width=\"2\"/>" +
               labels + "</svg>";
    }

    // Vitrine autonome : CSS integre, aucun script ni ressource externe
    private static string BuildShowcaseHtml(PromotionPlayerData data,
        IReadOnlyList<(VideoClip Clip, string FileName)> clips, bool hasCard, string radarSvg)
    {
        Func<string, string> enc = WebUtility.HtmlEncode;
        var strengths = data.TopStrengths.Count == 0
            ? "<p>Aucun point fort mesuré pour le moment.</p>"
            : "<ul>" + string.Concat(data.TopStrengths.Select(s =>
                $"<li>{enc(s.Label)} : <strong>{s.Value}</strong></li>")) + "</ul>";

        var videos = string.Concat(clips.Select((c, i) =>
            $"<figure><video controls preload=\"metadata\" src=\"clips/{enc(c.FileName)}\"></video><figcaption>{enc(c.Clip.Title)}</figcaption></figure>"));

        var card = hasCard
            ? "<img class=\"card\" src=\"carte-joueur.png\" alt=\"Carte du joueur\">"
            : "";

        return $$"""
            <!DOCTYPE html>
            <html lang="fr">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>{{enc(data.FirstName)}} {{enc(data.LastName)}} — {{enc(data.PositionLabel)}}</title>
            <style>
              body { margin: 0; font-family: system-ui, Segoe UI, sans-serif; background: #0a1324; color: #e8eef8; }
              main { max-width: 960px; margin: 0 auto; padding: 32px 20px 48px; }
              h1 { font-size: 34px; margin: 0 0 6px; }
              h2 { font-size: 20px; margin: 28px 0 10px; color: #4ade80; }
              .meta { color: #8a9ab8; font-size: 16px; margin: 0 0 18px; }
              .card { max-width: 100%; border-radius: 12px; display: block; margin: 0 0 20px; }
              .grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(280px, 1fr)); gap: 16px; }
              figure { margin: 0; background: #13223a; border-radius: 12px; padding: 12px; }
              video { width: 100%; border-radius: 8px; background: #000; }
              figcaption { margin-top: 8px; color: #8a9ab8; font-size: 14px; }
              li { margin: 4px 0; }
              footer { margin-top: 36px; color: #8a9ab8; font-size: 13px; }
            </style>
            </head>
            <body>
            <main>
              <h1>{{enc(data.FirstName)}} {{enc(data.LastName)}}</h1>
              <p class="meta">{{enc(data.PositionLabel)}} · {{data.AgeYears}} ans · {{enc(data.ClubName)}}</p>
              {{card}}
              <h2>Style de jeu</h2>
              <p>{{enc(data.StyleLabel)}}</p>
              <h2>Points forts</h2>
              {{strengths}}
              <h2>Radar</h2>
              {{radarSvg}}
              <h2>Vidéos</h2>
              <div class="grid">{{videos}}</div>
              <footer>Profil généré avec Vision — statistiques issues des marqueurs du staff.</footer>
            </main>
            </body>
            </html>
            """;
    }
}
