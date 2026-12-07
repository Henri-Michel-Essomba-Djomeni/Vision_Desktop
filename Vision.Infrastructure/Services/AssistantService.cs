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

// Assistant IA par role : contexte anonyme limite aux droits du role
// (medical seulement pour les roles medicaux), fournisseur partage avec
// l'analyse video (factory, bascule unique, demonstration etiquetee).
public sealed class AssistantService : IAssistantService
{
    private static readonly HashSet<UserRole> AllowedRoles =
    [
        UserRole.Admin, UserRole.President, UserRole.VicePresident, UserRole.HeadCoach,
        UserRole.GoalkeeperCoach, UserRole.DefenderCoach, UserRole.MidfieldCoach,
        UserRole.AttackerCoach, UserRole.FitnessCoach, UserRole.Doctor,
        UserRole.Analyst, UserRole.Scout
    ];

    private static readonly HashSet<UserRole> MedicalRoles =
    [
        UserRole.Doctor, UserRole.HeadCoach, UserRole.FitnessCoach, UserRole.Admin
    ];

    private static readonly HashSet<UserRole> SquadRoles =
    [
        UserRole.President, UserRole.VicePresident, UserRole.Admin, UserRole.HeadCoach
    ];

    private readonly IDbContextFactory<VisionDbContext> _factory;
    private readonly ICurrentUserContext _user;
    private readonly IScoringEngine _engine;
    private readonly ISettingsService _settings;
    private readonly IAiClientFactory _aiFactory;
    private readonly DemoAiClient _demoAi;
    private readonly IAppSettingService _appSettings;
    private readonly IAuditLogService _audit;

    public AssistantService(IDbContextFactory<VisionDbContext> factory, ICurrentUserContext user,
        IScoringEngine engine, ISettingsService settings, IAiClientFactory aiFactory, DemoAiClient demoAi,
        IAppSettingService appSettings, IAuditLogService audit)
    {
        _factory = factory;
        _user = user;
        _engine = engine;
        _settings = settings;
        _aiFactory = aiFactory;
        _demoAi = demoAi;
        _appSettings = appSettings;
        _audit = audit;
    }

    public async Task<AssistantSessionInfo> GenerateAsync(AssistantRequest request, IProgress<string>? steps = null,
        CancellationToken cancellationToken = default)
    {
        EnsureAssistantRole();
        steps?.Report("Préparation du contexte…");

        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        string contextText;
        if (request.PlayerId.HasValue)
        {
            var player = await db.Players.Include(p => p.Injuries)
                .FirstOrDefaultAsync(p => p.Id == request.PlayerId.Value, cancellationToken)
                ?? throw new InvalidOperationException("Joueur introuvable.");
            AccessGuard.EnsureCanViewPlayer(_user, player);
            var data = await BuildPlayerDataAsync(player, cancellationToken);
            contextText = AssistantContextBuilder.BuildPlayer(data, MedicalRoles.Contains(_user.Role));
        }
        else
        {
            if (!SquadRoles.Contains(_user.Role))
                throw new UnauthorizedAccessException(
                    "La synthèse d'effectif est réservée à la direction et à l'entraîneur principal.");
            var players = await AccessGuard.FilterPlayers(db.Players.AsNoTracking().Include(p => p.Injuries), _user)
                .ToListAsync(cancellationToken);
            var datas = new List<AssistantPlayerData>();
            foreach (var player in players) datas.Add(await BuildPlayerDataAsync(player, cancellationToken));
            var activeInjuries = players.Sum(p => p.Injuries.Count(i => i.ActualReturn == null));
            contextText = AssistantContextBuilder.BuildSquad(datas, activeInjuries);
        }

        var demo = await _appSettings.GetAsync(_user.UserId, AiSettingKeys.DemoMode, cancellationToken) == "true";
        AiProviderSelection? selection = null;
        if (!demo)
        {
            selection = await _aiFactory.ResolveAsync(cancellationToken)
                        ?? throw new InvalidOperationException(
                            "Assistant IA non configuré : renseignez la clé API dans Paramètres > Intégrations, " +
                            "ou activez le mode démonstration.");
            if (!await _aiFactory.PrivacyAcceptedAsync(selection.Provider, cancellationToken))
                throw new InvalidOperationException(
                    "Avis de confidentialité non accepté : l'envoi de données à un service d'IA tiers requiert votre accord.");
        }

        var activeProvider = selection?.Provider ?? AiProvider.Anthropic;
        var model = await _aiFactory.GetModelAsync(activeProvider, cancellationToken);
        var fallbackModel = selection?.FallbackProvider != null
            ? await _aiFactory.GetModelAsync(selection.FallbackProvider.Value, cancellationToken)
            : model;

        steps?.Report(demo ? "Génération du conseil de démonstration…" : "Envoi au service d'IA…");
        var (system, userText) = AssistantPromptBuilder.Build(_user.Role, contextText,
            request.TemplateKey, request.Question);

        string raw;
        var usedProvider = activeProvider;
        var usedModel = model;
        if (demo)
        {
            raw = await _demoAi.SendAdviceAsync(
                new AiRequest(model, system, userText, [], MaxTokens: 2000), cancellationToken);
        }
        else
        {
            try
            {
                raw = await selection!.Client.SendAsync(
                    new AiRequest(model, system, userText, [], MaxTokens: 2000), cancellationToken);
            }
            catch (AiApiException ex) when (ex.Retryable && selection.FallbackClient != null)
            {
                steps?.Report("Nouvelle tentative avec l'autre fournisseur…");
                raw = await selection.FallbackClient.SendAsync(
                    new AiRequest(fallbackModel, system, userText, [], MaxTokens: 2000), cancellationToken);
                usedProvider = selection.FallbackProvider!.Value;
                usedModel = fallbackModel;
            }
        }

        steps?.Report("Lecture du conseil…");
        var advice = AssistantAdviceParser.Parse(raw);

        var session = new AssistantSession
        {
            UserId = _user.UserId,
            PlayerId = request.PlayerId,
            Role = _user.Role,
            TemplateKey = request.TemplateKey,
            Prompt = userText,
            ResultJson = raw,
            Provider = demo ? "demo" : usedProvider.ToString().ToLowerInvariant(),
            Model = $"{(demo ? "demo" : usedProvider.ToString().ToLowerInvariant())}:{usedModel}",
            IsDemo = demo,
            CreatedAt = DateTime.UtcNow
        };
        db.AssistantSessions.Add(session);
        await db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync(_user.UserId, demo ? "AssistantGenerateDemo" : "AssistantGenerate",
            "AssistantSession", session.Id.ToString());
        return ToInfo(session);
    }

    public async Task<IReadOnlyList<AssistantSessionInfo>> ListForUserAsync(
        CancellationToken cancellationToken = default)
    {
        EnsureAssistantRole();
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var query = db.AssistantSessions.AsNoTracking().AsQueryable();
        if (_user.Role is not (UserRole.Admin or UserRole.HeadCoach))
            query = query.Where(s => s.UserId == _user.UserId);

        var rows = await query.OrderByDescending(s => s.CreatedAt).ToListAsync(cancellationToken);
        return rows.Select(ToInfo).ToList();
    }

    public async Task DeleteAsync(Guid sessionId, CancellationToken cancellationToken = default)
    {
        EnsureAssistantRole();
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var session = await db.AssistantSessions
            .FirstOrDefaultAsync(s => s.Id == sessionId, cancellationToken)
            ?? throw new InvalidOperationException("Session d'assistant introuvable.");
        if (session.UserId != _user.UserId && _user.Role is not (UserRole.Admin or UserRole.HeadCoach))
            throw new UnauthorizedAccessException("Cette session appartient à un autre utilisateur.");
        db.AssistantSessions.Remove(session);
        await db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync(_user.UserId, "AssistantDelete", "AssistantSession", sessionId.ToString());
    }

    public async Task AcceptPrivacyAsync(AiProvider provider, CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsureAuthenticated(_user);
        await _appSettings.SetAsync(_user.UserId, AiSettingKeys.PrivacyKey(provider), "true", cancellationToken);
    }

    private void EnsureAssistantRole()
    {
        AccessGuard.EnsureAuthenticated(_user);
        if (!AllowedRoles.Contains(_user.Role))
            throw new UnauthorizedAccessException("L'assistant IA n'est pas accessible pour ce rôle.");
    }

    private async Task<AssistantPlayerData> BuildPlayerDataAsync(Player player,
        CancellationToken cancellationToken)
    {
        var today = DateTime.Today;
        var config = await _settings.GetConfigAsync();
        var input = ScoringInputBuilder.Build(player, today);
        var score = _engine.Compute(input, config);

        var activeInjury = player.Injuries
            .Where(i => i.ActualReturn == null)
            .OrderByDescending(i => i.StartDate)
            .FirstOrDefault();

        return new AssistantPlayerData(
            Labels.Position(player.PrimaryPosition),
            player.Age(today),
            score.CurrentAbility,
            score.Potential,
            score.Performance,
            score.Strengths.Select(d => Labels.Attribute(d.Attribute)).ToList(),
            score.Weaknesses.Select(d => Labels.Attribute(d.Attribute)).ToList(),
            input.Matches.Where(m => m.Date > today.AddDays(-7)).Sum(m => m.MinutesPlayed),
            input.Matches.Where(m => m.Date > today.AddDays(-28)).Sum(m => m.MinutesPlayed),
            activeInjury == null ? null : $"{activeInjury.Type} ({activeInjury.BodyPart})",
            score.InjuryRisk);
    }

    private static AssistantSessionInfo ToInfo(AssistantSession session)
    {
        AssistantAdvice? advice = null;
        try { advice = AssistantAdviceParser.Parse(session.ResultJson); }
        catch { advice = null; }
        return new AssistantSessionInfo(
            session.Id, session.UserId, session.PlayerId, session.Role, session.TemplateKey,
            session.Prompt, session.ResultJson, session.Provider, session.Model,
            session.IsDemo, session.CreatedAt, advice);
    }
}
