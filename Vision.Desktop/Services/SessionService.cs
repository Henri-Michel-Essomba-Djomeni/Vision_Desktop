using Vision.Domain.Entities;

namespace Vision.Desktop.Services;

public interface ISessionService
{
    User? CurrentUser { get; }
    event EventHandler? Changed;
    void SetUser(User? user);
}

public class SessionService : ISessionService
{
    public User? CurrentUser { get; private set; }
    public event EventHandler? Changed;

    public void SetUser(User? user)
    {
        CurrentUser = user;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
