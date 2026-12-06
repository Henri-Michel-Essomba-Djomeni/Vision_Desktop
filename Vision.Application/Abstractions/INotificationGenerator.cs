namespace Vision.Application.Abstractions;

// Genere les alertes automatiques pour l'utilisateur connecte (login + toutes les 15 min)
public interface INotificationGenerator
{
    Task<int> GenerateAsync(CancellationToken cancellationToken = default);
}
