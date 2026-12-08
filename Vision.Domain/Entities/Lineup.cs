using Vision.Domain.Enums;

namespace Vision.Domain.Entities;

// Composition d'equipe (onze + remplaçants) sur une formation choisie
public class Lineup
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public FormationCode FormationCode { get; set; } = FormationCode.Four333;
    public string? Opponent { get; set; }
    public DateTime? MatchDate { get; set; }
    public string? Notes { get; set; }
    public LineupStatus Status { get; set; } = LineupStatus.Draft;
    public Guid CreatedById { get; set; }
    public User? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? PublishedAt { get; set; }

    public List<LineupSlot> Slots { get; set; } = new();
}

// Poste d'une composition : titulaire ou remplaçant, joueur facultatif
public class LineupSlot
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid LineupId { get; set; }
    public Lineup? Lineup { get; set; }
    public int SlotIndex { get; set; }
    public Position SlotPosition { get; set; }
    public Guid? PlayerId { get; set; }
    public Player? Player { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public bool IsStarter { get; set; } = true;
    public bool IsCaptain { get; set; }
    public string? Instruction { get; set; }
}

// Note tactique ou stratégique liee ou non a une composition
public class Strategy
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "";
    public string Content { get; set; } = "";
    public DateTime? MatchDate { get; set; }
    public Guid? LineupId { get; set; }
    public Lineup? Lineup { get; set; }
    public StrategyVisibility Visibility { get; set; } = StrategyVisibility.Staff;
    public Guid CreatedById { get; set; }
    public User? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? PublishedAt { get; set; }
}

// Seance d'entrainement ciblee sur des postes (noms d'enum separes par des virgules)
public class TrainingSession
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime Date { get; set; }
    public TrainingType Type { get; set; } = TrainingType.Tactical;
    public string Title { get; set; } = "";
    public string Details { get; set; } = "";
    public Guid CoachId { get; set; }
    public User? Coach { get; set; }
    public string TargetPositions { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
