using Vision.Application.Models;

namespace Vision.Application.Abstractions;

// Analyses IA des clips video : declenchement controle (consentement,
// confidentialite, cle ou demonstration), extraction d'images, historique.
public interface IVideoAnalysisService
{
    Task<VideoAnalysisInfo> AnalyzeAsync(Guid clipId, IProgress<string>? steps = null,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<VideoAnalysisInfo>> ListForClipAsync(Guid clipId,
        CancellationToken cancellationToken = default);
    Task DeleteAnalysisAsync(Guid analysisId, CancellationToken cancellationToken = default);

    // Acceptation de l'avis de confidentialite pour ce fournisseur
    Task AcceptPrivacyAsync(AiProvider provider, CancellationToken cancellationToken = default);
}
