using System.Text.RegularExpressions;
using Vision.Domain.Enums;

namespace Vision.Application.Models;

// Identite du bot renvoyee par getMe
public sealed record TelegramBotInfo(string Id, string FirstName, string Username)
{
    public string DisplayName => string.IsNullOrWhiteSpace(Username) ? FirstName : $"@{Username}";
}

// Mise a jour minimale de getUpdates
public sealed record TelegramUpdate(long UpdateId, string? ChatId, string? Text, string? Username);

// Code de liaison affiche a l'utilisateur
public sealed record TelegramLinkCode(string Code, string BotUsername, DateTime ExpiresAt);

public enum TelegramLinkState { Pending, Linked, Expired, NotConfigured, InvalidCode }

public sealed record TelegramLinkStatus(TelegramLinkState State, string Message)
{
    public static TelegramLinkStatus Waiting(string message = "En attente du message /start dans Telegram.")
        => new(TelegramLinkState.Pending, message);
}

// Message transmis a un canal (le chat id n'est utilise que par Telegram)
public sealed record NotificationChannelMessage(string Title, string Body, string? TelegramChatId);

public sealed record NotificationChannelResult(bool Success, string? Error)
{
    public static NotificationChannelResult Ok() => new(true, null);
    public static NotificationChannelResult Fail(string error) => new(false, error);
}

// Canaux choisis pour un envoi manuel
public sealed record NotificationChannelOptions(bool InApp, bool Telegram)
{
    public static NotificationChannelOptions InAppOnly => new(true, false);
    public static NotificationChannelOptions Both => new(true, true);
}

// Resultat detaille d'un envoi multi-canaux
public sealed record NotificationSendResult(
    int InAppCount,
    int TelegramSent,
    int TelegramFailed,
    int PlayersWithoutTelegram,
    string? TelegramError);

// Exception publique du client Telegram : le message ne contient jamais le jeton
public sealed class TelegramApiException : Exception
{
    public TelegramApiException(string message, bool retryable = false) : base(message)
        => Retryable = retryable;

    public bool Retryable { get; }
}

// Defense en profondeur : masque un eventuel jeton dans un texte affiche
public static partial class TelegramRedaction
{
    public static string Redact(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        return TokenPattern().Replace(text, "bot***");
    }

    [GeneratedRegex(@"bot\d+:[A-Za-z0-9_-]+", RegexOptions.IgnoreCase)]
    private static partial Regex TokenPattern();
}
