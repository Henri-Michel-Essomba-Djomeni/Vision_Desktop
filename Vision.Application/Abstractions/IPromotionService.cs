using Vision.Application.Models;

namespace Vision.Application.Abstractions;

// Promotion d'un joueur : apercu, legende (deterministe ou amelioree par l'IA),
// generation du pack ou de la vitrine, historique des publications.
public interface IPromotionService
{
    Task<IReadOnlyList<PromotionClipCandidate>> ListCandidateClipsAsync(Guid playerId,
        CancellationToken cancellationToken = default);
    Task<string> BuildCaptionAsync(Guid playerId, CancellationToken cancellationToken = default);
    Task<string> ImproveCaptionAsync(Guid playerId, CancellationToken cancellationToken = default);
    Task<PromotionResult> GenerateAsync(PromotionGenerateRequest request, IProgress<double>? progress = null,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SocialPostInfo>> ListAsync(CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid postId, CancellationToken cancellationToken = default);
}
