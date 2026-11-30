namespace Vision.Desktop.Services;

// Nombre d'alertes affiche sur la cloche (alimente par le tableau de bord)
public interface IAlertService
{
    int Count { get; }
    event EventHandler? Changed;
    void Set(int count);
}

public class AlertService : IAlertService
{
    public int Count { get; private set; }
    public event EventHandler? Changed;

    public void Set(int count)
    {
        Count = count;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
