using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Application.Security;
using Vision.Application.Video;
using Vision.Domain.Entities;
using Vision.Domain.Enums;
using Vision.Infrastructure.Data;
using Vision.Infrastructure.Security;

namespace Vision.Infrastructure.Services;

// Orchestre l'analyse IA d'un clip : controles (permission, portee,
// consentement, confidentialite, cle ou demonstration), extraction des
// images dans un dossier temporaire toujours nettoye, appel du modele,
// parsing et enregistrement (les echecs gardent un message lisible).
public sealed class VideoAnalysisService : IVideoAnalysisService
{
    private readonly IDbContextFactory<VisionDbContext> _factory;
    private readonly ICurrentUserContext _user;
    private readonly IFfmpegService _ffmpeg;
    private readonly IAiClientFactory _aiFactory;
    private readonly DemoAiClient _demoAi;
    private readonly IAppSettingService _appSettings;
    private readonly ISecretStore _secrets;
    private readonly IAuditLogService _audit;
    private readonly string _tempRoot;

    public VideoAnalysisService(IDbContextFactory<VisionDbContext> factory, ICurrentUserContext user,
        IFfmpegService ffmpeg, IAiClientFactory aiFactory, DemoAiClient demoAi, IAppSettingService appSettings,
        ISecretStore secrets, IAuditLogService audit, string? tempRoot = null)
    {
        _factory = factory;
        _user = user;
        _ffmpeg = ffmpeg;
        _aiFactory = aiFactory;
        _demoAi = demoAi;
        _appSettings = appSettings;
        _secrets = secrets;
        _audit = audit;
        _tempRoot = tempRoot ?? Path.GetTempPath();
    }

    public async Task<VideoAnalysisInfo> AnalyzeAsync(Guid clipId, IProgress<string>? steps = null,
        CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsurePermission(_user, Permission.RunVideoAnalysis);

        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var clip = await db.VideoClips.Include(c => c.Player)
            .FirstOrDefaultAsync(c => c.Id == clipId, cancellationToken)
            ?? throw new InvalidOperationException("Clip vidéo introuvable.");
        var player = clip.Player!;
        AccessGuard.EnsureCanViewPlayer(_user, player);

        if (!clip.ConsentConfirmed)
            throw new InvalidOperationException(
                "Le consentement du joueur n'est pas enregistré pour ce clip : l'analyse IA est refusée.");
        if (player.Age(DateTime.Today) < 18 && string.IsNullOrWhiteSpace(clip.ConsentNote))
            throw new InvalidOperationException(
                "Joueur mineur sans note de consentement enregistrée : l'analyse IA est refusée.");

        var demo = await _appSettings.GetAsync(_user.UserId, AiSettingKeys.DemoMode, cancellationToken) == "true";

        AiProviderSelection? selection = null;
        if (!demo)
        {
            selection = await _aiFactory.ResolveAsync(cancellationToken);
            if (selection == null)
                throw new InvalidOperationException(
                    "Assistant IA non configuré : renseignez la clé API dans Paramètres > Intégrations, " +
                    "ou activez le mode démonstration.");

            if (!await _aiFactory.PrivacyAcceptedAsync(selection.Provider, cancellationToken))
                throw new InvalidOperationException(
                    "Avis de confidentialité non accepté : l'envoi d'images à un service d'IA tiers requiert votre accord.");
        }

        var activeProvider = selection?.Provider ?? AiProvider.Anthropic;
        var model = await GetModelAsync(activeProvider, cancellationToken);
        var fallbackModel = selection?.FallbackProvider != null
            ? await GetModelAsync(selection.FallbackProvider.Value, cancellationToken)
            : model;

        var interval = AiSettingKeys.DefaultFrameIntervalSec;
        var intervalRaw = await _appSettings.GetAsync(_user.UserId, AiSettingKeys.FrameIntervalSec, cancellationToken);
        if (double.TryParse(intervalRaw, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed) && parsed > 0)
            interval = parsed;

        var analysis = new VideoAnalysis
        {
            ClipId = clip.Id,
            GeneratedAt = DateTime.UtcNow,
            Model = demo
                ? $"demo:{model}"
                : $"{ProviderLabel(activeProvider)}:{model}",
            Status = VideoAnalysisStatus.Pending,
            Summary = "",
            RawJson = "",
            IsDemo = demo,
            CreatedById = _user.UserId
        };
        db.VideoAnalyses.Add(analysis);
        await db.SaveChangesAsync(cancellationToken);

        var framesDir = Path.Combine(_tempRoot, "vision-ai-frames-" + Guid.NewGuid().ToString("N"));
        try
        {
            steps?.Report("Extraction des images de la vidéo…");
            Directory.CreateDirectory(framesDir);

            var markers = await db.VideoMarkers.AsNoTracking().Where(m => m.ClipId == clip.Id)
                .OrderBy(m => m.TimeSec).ToListAsync(cancellationToken);
            var instants = FrameSelector.Select(clip.DurationSec,
                markers.Select(m => m.TimeSec).ToList(), interval);

            var frames = new List<AiImageFrame>();
            for (var i = 0; i < instants.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var framePath = Path.Combine(framesDir, $"frame-{i:00}.jpg");
                await _ffmpeg.ExtractFrameAsync(clip.FilePath, framePath, instants[i], cancellationToken);
                frames.Add(new AiImageFrame(await File.ReadAllBytesAsync(framePath, cancellationToken), instants[i]));
            }

            steps?.Report(demo
                ? "Génération de l'analyse de démonstration…"
                : "Envoi des images au service d'IA…");
            var context = new AiClipContext(
                Labels.Position(player.PrimaryPosition),
                player.Age(DateTime.Today),
                markers.Select(m => new VideoMarkerInfo(m.Id, m.ClipId, m.TimeSec, m.Type, m.Note)).ToList());
            var (system, userText) = VideoAnalysisPromptBuilder.Build(context);
            string raw;
            if (demo)
            {
                raw = await _demoAi.SendAsync(
                    new AiRequest(model, system, userText, frames, MaxTokens: 2000), cancellationToken);
            }
            else
            {
                try
                {
                    raw = await selection!.Client.SendAsync(
                        new AiRequest(model, system, userText, frames, MaxTokens: 2000), cancellationToken);
                }
                catch (AiApiException ex) when (ex.Retryable && selection.FallbackClient != null)
                {
                    // Bascule unique vers l'autre fournisseur (reglage active)
                    steps?.Report("Nouvelle tentative avec l'autre fournisseur…");
                    raw = await selection.FallbackClient.SendAsync(
                        new AiRequest(fallbackModel, system, userText, frames, MaxTokens: 2000), cancellationToken);
                    analysis.Model = $"{ProviderLabel(selection.FallbackProvider!.Value)}:{fallbackModel}";
                }
            }

            steps?.Report("Lecture de l'analyse…");
            var result = VideoAnalysisParser.Parse(raw);
            analysis.Status = VideoAnalysisStatus.Done;
            analysis.Summary = result.Summary;
            analysis.RawJson = raw;
            analysis.FramesCount = frames.Count;
            analysis.ErrorMessage = null;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            analysis.Status = VideoAnalysisStatus.Failed;
            analysis.ErrorMessage = "Analyse annulée.";
            await SaveQuietlyAsync(db, cancellationToken);
            throw;
        }
        catch (Exception ex)
        {
            analysis.Status = VideoAnalysisStatus.Failed;
            analysis.ErrorMessage = await CleanErrorAsync(ex, cancellationToken);
        }
        finally
        {
            try { if (Directory.Exists(framesDir)) Directory.Delete(framesDir, recursive: true); }
            catch { /* nettoyage au mieux */ }
        }

        await db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync(_user.UserId, demo ? "AnalyzeVideoAiDemo" : "AnalyzeVideoAi",
            "VideoAnalysis", analysis.Id.ToString());
        return ToInfo(analysis);
    }

    public async Task<IReadOnlyList<VideoAnalysisInfo>> ListForClipAsync(Guid clipId,
        CancellationToken cancellationToken = default)
    {
        // Le joueur peut lire les analyses de ses clips visibles dans son espace
        if (_user.Role == UserRole.Player)
            AccessGuard.EnsureAuthenticated(_user);
        else
            AccessGuard.EnsurePermission(_user, Permission.RunVideoAnalysis);
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var clip = await db.VideoClips.Include(c => c.Player)
            .FirstOrDefaultAsync(c => c.Id == clipId, cancellationToken)
            ?? throw new InvalidOperationException("Clip vidéo introuvable.");
        AccessGuard.EnsureCanViewPlayer(_user, clip.Player!);
        if (_user.Role == UserRole.Player && !clip.VisibleToPlayer)
            throw new UnauthorizedAccessException("Cette vidéo n'est pas visible dans votre espace.");

        var rows = await db.VideoAnalyses.AsNoTracking().Where(a => a.ClipId == clipId)
            .OrderByDescending(a => a.GeneratedAt).ToListAsync(cancellationToken);
        return rows.Select(ToInfo).ToList();
    }

    public async Task DeleteAnalysisAsync(Guid analysisId, CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsurePermission(_user, Permission.RunVideoAnalysis);
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var analysis = await db.VideoAnalyses.Include(a => a.Clip).ThenInclude(c => c!.Player)
            .FirstOrDefaultAsync(a => a.Id == analysisId, cancellationToken)
            ?? throw new InvalidOperationException("Analyse introuvable.");
        AccessGuard.EnsureCanViewPlayer(_user, analysis.Clip!.Player!);
        db.VideoAnalyses.Remove(analysis);
        await db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync(_user.UserId, "DeleteVideoAnalysis", "VideoAnalysis", analysisId.ToString());
    }

    public async Task AcceptPrivacyAsync(AiProvider provider, CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsureAuthenticated(_user);
        await _appSettings.SetAsync(_user.UserId, AiSettingKeys.PrivacyKey(provider), "true", cancellationToken);
    }

    private async Task<string> GetModelAsync(AiProvider provider, CancellationToken cancellationToken)
    {
        var configured = await _appSettings.GetAsync(_user.UserId, AiSettingKeys.ModelKey(provider), cancellationToken);
        if (!string.IsNullOrWhiteSpace(configured)) return configured.Trim();
        if (provider == AiProvider.Anthropic)
        {
            var legacy = await _appSettings.GetAsync(_user.UserId, AiSettingKeys.Model, cancellationToken);
            if (!string.IsNullOrWhiteSpace(legacy)) return legacy.Trim();
        }
        return AiSettingKeys.DefaultModelFor(provider);
    }

    private static string ProviderLabel(AiProvider provider) => provider.ToString().ToLowerInvariant();

    private static VideoAnalysisInfo ToInfo(VideoAnalysis analysis)
    {
        VideoAnalysisResult? result = null;
        if (analysis.Status == VideoAnalysisStatus.Done && !string.IsNullOrWhiteSpace(analysis.RawJson))
        {
            try { result = VideoAnalysisParser.Parse(analysis.RawJson); }
            catch { result = null; }
        }
        return new VideoAnalysisInfo(
            analysis.Id, analysis.ClipId, analysis.GeneratedAt, analysis.Model, analysis.Status,
            analysis.Summary, analysis.FramesCount, analysis.IsDemo, analysis.ErrorMessage, result);
    }

    // Defense en profondeur : la cle ne doit jamais apparaitre dans un message affiche
    private async Task<string> CleanErrorAsync(Exception ex, CancellationToken cancellationToken)
    {
        var message = ex is AiApiException or VideoAnalysisParseException or FfmpegException
            ? ex.Message
            : "L'analyse IA a échoué. Vérifiez la configuration (Paramètres > Intégrations) puis réessayez.";
        try
        {
            foreach (var secretKey in new[]
                     {
                         SecretKeys.AnthropicApiKey, SecretKeys.GeminiApiKey, SecretKeys.AiApiKey
                     })
            {
                var key = await _secrets.GetAsync(secretKey, cancellationToken);
                if (!string.IsNullOrEmpty(key))
                    message = message.Replace(key, "***", StringComparison.Ordinal);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch { /* secrets illisibles : le message reste propre par construction */ }
        return message;
    }

    private static async Task SaveQuietlyAsync(VisionDbContext db, CancellationToken cancellationToken)
    {
        try { await db.SaveChangesAsync(CancellationToken.None); }
        catch { /* l'annulation prime sur l'enregistrement */ }
    }
}
