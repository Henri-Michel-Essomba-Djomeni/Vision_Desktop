using System.Security.Cryptography;

namespace Vision.Application.Notifications;

// Regles pures des codes de liaison Telegram (testables sans reseau ni base)
public static class TelegramLinkCodes
{
    public const int Length = 6;
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    // Alphabet sans caracteres ambigus (0/O, 1/I/L)
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public static string Generate()
    {
        var chars = new char[Length];
        for (var i = 0; i < Length; i++)
            chars[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        return new string(chars);
    }

    // Reconnait "/start CODE" (insensible a la casse pour la commande)
    public static bool TryParseStart(string? text, out string code)
    {
        code = "";
        if (string.IsNullOrWhiteSpace(text)) return false;

        var parts = text.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2) return false;
        if (!parts[0].Equals("/start", StringComparison.OrdinalIgnoreCase)) return false;

        code = parts[1].Trim().ToUpperInvariant();
        return code.Length > 0;
    }

    public static bool Matches(string? text, string expectedCode) =>
        TryParseStart(text, out var code) &&
        string.Equals(code, expectedCode.Trim().ToUpperInvariant(), StringComparison.Ordinal);

    public static bool IsExpired(DateTime expiresAt, DateTime now) => now >= expiresAt;
}
