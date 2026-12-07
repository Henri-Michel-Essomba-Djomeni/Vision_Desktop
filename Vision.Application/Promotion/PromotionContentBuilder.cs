using System.Globalization;
using System.Text;
using Vision.Application.Models;
using Vision.Application.Scoring;

namespace Vision.Application.Promotion;

// Legende deterministe (sans IA) construite uniquement a partir de donnees
// publiables : la structure PromotionPlayerData ne peut pas contenir de
// donnee sensible (adresse, telephone, sante, contrat, naissance exacte).
public static class PromotionContentBuilder
{
    public static string BuildCaption(PromotionPlayerData data)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"{data.FirstName} {data.LastName} — {data.PositionLabel}");
        builder.AppendLine($"{data.AgeYears} ans · {data.ClubName}");
        if (!string.IsNullOrWhiteSpace(data.StyleLabel))
            builder.AppendLine($"Style de jeu : {data.StyleLabel}");
        if (data.TopStrengths.Count > 0)
        {
            builder.Append("Points forts : ");
            builder.Append(string.Join(" · ",
                data.TopStrengths.Take(3).Select(s => $"{s.Label} {s.Value}")));
            builder.AppendLine();
        }
        return builder.ToString().TrimEnd();
    }

    public static string BuildHashtags(PromotionPlayerData data)
    {
        var tags = new List<string> { "#Football", "#Talent", "#Vision" };
        var positionTag = "#" + Slug(data.PositionLabel);
        if (positionTag.Length > 1 && !tags.Contains(positionTag)) tags.Add(positionTag);
        return string.Join(" ", tags);
    }

    public static string CaptionWithHashtags(PromotionPlayerData data) =>
        BuildCaption(data) + "\n\n" + BuildHashtags(data);

    // Hashtag sans accents ni espaces : « Défenseur central » -> DefenseurCentral
    public static string Slug(string text)
    {
        var normalized = text.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder();
        var upperNext = true;
        foreach (var c in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(c))
            {
                builder.Append(upperNext && char.IsLetter(c) ? char.ToUpperInvariant(c) : c);
                upperNext = false;
            }
            else
            {
                upperNext = true;
            }
        }
        return builder.ToString();
    }
}
