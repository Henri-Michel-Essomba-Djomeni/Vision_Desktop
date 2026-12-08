using Vision.Application.Models;
using Vision.Application.Tactics;
using Vision.Domain.Enums;

namespace Vision.Application.Abstractions;

// Compositions d'equipe : permissions et portee appliquees dans le service
// (Admin/HeadCoach gerent tout, coachs de poste et Analyst proposent dans
// leur portee, le joueur ne voit que les compositions publiees le contenant)
public interface ILineupService
{
    Task<IReadOnlyList<LineupInfo>> GetVisibleAsync(CancellationToken cancellationToken = default);
    Task<LineupInfo> GetAsync(Guid lineupId, CancellationToken cancellationToken = default);

    // Preview de la proposition automatique dans la portee du role (sans persister)
    Task<LineupSuggestion> SuggestPlayersAsync(FormationCode formation,
        CancellationToken cancellationToken = default);

    Task<LineupInfo> CreateAsync(LineupCreateRequest request, CancellationToken cancellationToken = default);
    Task<LineupInfo> UpdateSlotsAsync(Guid lineupId, IReadOnlyList<LineupSlotUpdate> slots,
        CancellationToken cancellationToken = default);

    // Applique la proposition automatique aux postes et retourne le resultat
    Task<LineupSuggestion> SuggestAsync(Guid lineupId, CancellationToken cancellationToken = default);

    // Publication reservee a l'Admin et au HeadCoach (validation sans erreur bloquante)
    Task<LineupInfo> PublishAsync(Guid lineupId, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid lineupId, CancellationToken cancellationToken = default);

    // Joueurs visibles dans la portee du role, avec score et disponibilite (panneau)
    Task<IReadOnlyList<LineupPlayerInfo>> GetAvailablePlayersAsync(
        CancellationToken cancellationToken = default);

    // Modification des metadonnees (nom, adversaire, date, notes) par l'editeur autorise
    Task<LineupInfo> UpdateMetaAsync(Guid lineupId, LineupCreateRequest request,
        CancellationToken cancellationToken = default);

    // Compteurs avant publication (notifies / sans compte joueur)
    Task<LineupPublishPreview> GetPublishPreviewAsync(Guid lineupId,
        CancellationToken cancellationToken = default);
}
