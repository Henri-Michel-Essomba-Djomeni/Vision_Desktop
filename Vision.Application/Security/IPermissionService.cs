using Vision.Domain.Enums;

namespace Vision.Application.Security;

public interface IPermissionService
{
    bool Can(UserRole role, Permission permission);
    IReadOnlySet<Permission> PermissionsFor(UserRole role);
    IReadOnlySet<Position> AllowedPositions(UserRole role);
}
