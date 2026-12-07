using System.Diagnostics;
using System.Reflection;

namespace Vision.Application.Display;

// Texte lisible d'un objet affiche dans une liste : premiere propriete
// publique non vide parmi Label, DisplayName, Name, FullName, Title, Text,
// sinon ToString(). Garde-fou central contre les « Type { Prop = ... } ».
public static class DisplayText
{
    private static readonly string[] PreferredProperties =
        ["Label", "DisplayName", "Name", "FullName", "Title", "Text"];

    public static string Resolve(object? value)
    {
        if (value == null) return "";
        if (value is string text) return text;

        var type = value.GetType();
        foreach (var name in PreferredProperties)
        {
            var property = type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            if (property == null || property.GetIndexParameters().Length > 0) continue;
            var propValue = property.GetValue(value);
            if (propValue == null) continue;
            var rendered = propValue.ToString();
            if (!string.IsNullOrWhiteSpace(rendered)) return rendered;
        }

        var fallback = value.ToString() ?? "";
        if (LooksLikeRecordToString(fallback))
        {
            Debug.Fail(
                $"DisplayText: le type {type.Name} n'a aucune propriete lisible " +
                "(Label, DisplayName, Name, FullName, Title, Text) et s'affiche en objet brut.");
        }
        return fallback;
    }

    // Motif des ToString de records : « TypeName { Prop = valeur, ... } »
    public static bool LooksLikeRecordToString(string text) =>
        System.Text.RegularExpressions.Regex.IsMatch(
            text, @"^\s*[\w.]+\s*\{\s*\w+\s*=", System.Text.RegularExpressions.RegexOptions.CultureInvariant);
}
