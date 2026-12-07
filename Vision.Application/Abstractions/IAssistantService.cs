using Vision.Application.Models;

namespace Vision.Application.Abstractions;

// Assistant IA par role : contexte anonyme limite aux droits du role,
// historique isole par utilisateur (HeadCoach et Admin voient tout).
public interface IAssistantService
{
    Task<AssistantSessionInfo> GenerateAsync(AssistantRequest request, IProgress<string>? steps = null,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AssistantSessionInfo>> ListForUserAsync(CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid sessionId, CancellationToken cancellationToken = default);
    Task AcceptPrivacyAsync(AiProvider provider, CancellationToken cancellationToken = default);
}
