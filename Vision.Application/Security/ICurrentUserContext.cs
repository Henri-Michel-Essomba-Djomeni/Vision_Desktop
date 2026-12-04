using Vision.Domain.Entities;
using Vision.Domain.Enums;

namespace Vision.Application.Security;

// Contexte de l'utilisateur connecte (singleton, branche sur la session)
public interface ICurrentUserContext
{
    User? CurrentUser { get; }
    bool IsAuthenticated { get; }
    Guid UserId { get; }
    UserRole Role { get; }
    Guid? PlayerId { get; }
    bool Can(Permission permission);
    IReadOnlySet<Position> AllowedPositions();
    event EventHandler? Changed;
    void SetUser(User? user);
}
