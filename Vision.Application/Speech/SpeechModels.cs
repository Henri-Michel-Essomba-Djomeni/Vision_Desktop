namespace Vision.Application.Speech;

// Segments destines a la lecture vocale : SectionKey vaut le nom de la
// JustificationSection (Summary, Strengths...) pour surligner la section lue.
public sealed record SpeechSegment(string SectionKey, string Text);

// Cles des reglages de lecture vocale stockes par utilisateur (AppSetting)
public static class SpeechSettingKeys
{
    public const string Enabled = "speech.enabled";
}
