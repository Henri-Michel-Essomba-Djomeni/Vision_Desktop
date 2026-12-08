namespace Vision.Domain.Entities;

// Sondage du staff sur un joueur : vote nominatif ou anonyme, cloture
// manuelle ou a la date prevue, resultats visibles par le joueur si publies
public class Poll
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlayerId { get; set; }
    public Player? Player { get; set; }
    public string Question { get; set; } = "";
    public Guid CreatedById { get; set; }
    public User? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ClosesAt { get; set; }
    public DateTime? ClosedAt { get; set; }
    public bool VisibleToPlayer { get; set; }
    public bool IsAnonymous { get; set; }

    public List<PollOption> Options { get; set; } = new();
    public List<PollVote> Votes { get; set; } = new();

    // Ouvert tant qu'il n'est ni cloture manuellement ni echeu
    public bool IsOpen(DateTime now) =>
        ClosedAt == null && (ClosesAt == null || ClosesAt > now);
}

// Choix propose dans un sondage
public class PollOption
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PollId { get; set; }
    public Poll? Poll { get; set; }
    public string Label { get; set; } = "";
    public int SortOrder { get; set; }
}

// Vote d'un utilisateur : un seul par votant et par sondage (index unique)
public class PollVote
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PollId { get; set; }
    public Poll? Poll { get; set; }
    public Guid OptionId { get; set; }
    public PollOption? Option { get; set; }
    public Guid VoterId { get; set; }
    public User? Voter { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;
}
