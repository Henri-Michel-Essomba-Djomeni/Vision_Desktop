using Vision.Application.Security;
using Vision.Domain.Entities;
using Vision.Domain.Enums;

namespace Vision.Desktop.Services;

public interface ISessionService
{
    User? CurrentUser { get; }
    event EventHandler? Changed;
    void SetUser(User? user);
}

public class SessionService : ISessionService, ICurrentUserContext
{
    private readonly IPermissionService _permissions;

    public SessionService(IPermissionService permissions)
    {
        _permissions = permissions;
    }

    public User? CurrentUser { get; private set; }
    public bool IsAuthenticated => CurrentUser != null;
    public Guid UserId => CurrentUser?.Id ?? Guid.Empty;
    public UserRole Role => CurrentUser?.Role ?? UserRole.Scout;
    public Guid? PlayerId => CurrentUser?.PlayerId;
    public event EventHandler? Changed;

    public bool Can(Permission permission) =>
        CurrentUser != null && _permissions.Can(CurrentUser.Role, permission);

    public IReadOnlySet<Position> AllowedPositions() =>
        CurrentUser != null ? _permissions.AllowedPositions(CurrentUser.Role) : new HashSet<Position>();

    public void SetUser(User? user)
    {
        CurrentUser = user;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
