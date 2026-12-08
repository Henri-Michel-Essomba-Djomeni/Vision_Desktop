namespace Vision.Application.Models;

// Choix d'un sondage, sans aucune information sur les votants
public sealed record PollOptionInfo(Guid Id, string Label);

// Resultat agrege d'un choix (jamais de votant expose)
public sealed record PollOptionResult(Guid OptionId, string Label, int Votes, double Percent);

// Vue d'un sondage : resultats agreges seulement, aucun votant identifie
public sealed record PollInfo(
    Guid Id,
    Guid PlayerId,
    string PlayerName,
    string Question,
    DateTime CreatedAt,
    DateTime? ClosesAt,
    bool VisibleToPlayer,
    bool IsAnonymous,
    bool IsOpen,
    bool IsClosed,
    IReadOnlyList<PollOptionInfo> Options,
    IReadOnlyList<PollOptionResult> Results,
    int TotalVotes,
    string ConsensusText,
    Guid? MyVoteOptionId);

// Creation d'un sondage par le staff (2 a 6 choix)
public sealed record PollCreateRequest(
    Guid PlayerId,
    string Question,
    IReadOnlyList<string> Options,
    DateTime? ClosesAt,
    bool VisibleToPlayer,
    bool IsAnonymous);
