namespace Vision.Application.Models;

// Apercu d'une ligne du fichier CSV d'import de joueurs
public sealed record PlayerImportRowPreview(
    int LineNumber,
    bool IsValid,
    bool IsDuplicate,
    string Reason,
    string DisplayName);

// Resultat de l'analyse complete d'un fichier d'import
public sealed record PlayerImportPreview(
    IReadOnlyList<PlayerImportRowPreview> Rows,
    int ValidCount,
    int InvalidCount,
    int DuplicateCount);

// Resume apres import effectif des lignes valides
public sealed record PlayerImportSummary(
    int ImportedCount,
    int InvalidCount,
    int DuplicateCount);
