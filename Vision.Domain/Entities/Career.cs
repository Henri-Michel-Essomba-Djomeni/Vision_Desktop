using Vision.Domain.Enums;
namespace Vision.Domain.Entities;

public class CareerEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlayerId { get; set; }
    public Player? Player { get; set; }
    public Guid ClubId { get; set; }
    public Club? Club { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public CareerEntryType Type { get; set; }
    public int Appearances { get; set; }
    public int Goals { get; set; }
    public decimal? TransferFee { get; set; }
}

public class Contract
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlayerId { get; set; }
    public Player? Player { get; set; }
    public Guid ClubId { get; set; }
    public Club? Club { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public decimal? AnnualSalary { get; set; }
    public decimal? ReleaseClause { get; set; }
}

public class CareerGoal
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlayerId { get; set; }
    public Player? Player { get; set; }
    public string Title { get; set; } = "";
    public GoalCategory Category { get; set; }
    public DateTime TargetDate { get; set; }
    public int Progress { get; set; } // 0 a 100
    public GoalStatus Status { get; set; } = GoalStatus.InProgress;
}
