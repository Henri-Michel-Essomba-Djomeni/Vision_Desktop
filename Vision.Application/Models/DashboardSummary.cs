using Vision.Domain.Enums;
namespace Vision.Application.Models;

public record TrendPointData(DateTime Date, double Value);
public record TopTalentItem(Guid PlayerId, string FullName, Position Position, int Age, PlayerProfile Profile, double Score);

public enum AlertKind { Contract, Injury, Data }
public record DashboardAlert(AlertKind Kind, Guid PlayerId, string Message, bool IsUrgent);

public class DashboardSummary
{
    public int PlayersTracked { get; set; }
    public int TalentsDetected { get; set; }
    public int ActiveInjuries { get; set; }
    public int HighRiskPlayers { get; set; }
    public int ExpiringContracts { get; set; }
    public int OpenGoals { get; set; }
    public double AverageTalentScore { get; set; }
    public List<TrendPointData> ScoreTrend { get; set; } = new();
    public List<TopTalentItem> TopTalents { get; set; } = new();
    public List<DashboardAlert> Alerts { get; set; } = new();
}
