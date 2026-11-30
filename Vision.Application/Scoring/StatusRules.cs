using Vision.Application.Models;
using Vision.Domain.Entities;
using Vision.Domain.Enums;
namespace Vision.Application.Scoring;

// Regles de statut utilisees par la carriere et le medical
public static class StatusRules
{
    public static ContractStatus ContractStatusOf(DateTime endDate, DateTime today) =>
        endDate.Date < today.Date ? ContractStatus.Expired
        : endDate.Date <= today.Date.AddDays(180) ? ContractStatus.ExpiringSoon
        : ContractStatus.Active;

    public static bool IsInjuryActive(Injury injury, DateTime today) =>
        injury.ActualReturn == null || injury.ActualReturn.Value.Date > today.Date;

    public static string SeverityText(InjurySeverity s) => s switch
    {
        InjurySeverity.Minor => "Légère",
        InjurySeverity.Moderate => "Modérée",
        _ => "Grave"
    };
}
