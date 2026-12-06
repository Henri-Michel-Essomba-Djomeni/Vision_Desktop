namespace Vision.Application.Models;

// Image extraite d'une video, envoyee en base64 au service d'IA
public sealed record AiImageFrame(byte[] JpegBytes, double TimeSec);

// Requete complete vers le modele IA : systeme, texte utilisateur et images
public sealed record AiRequest(
    string Model,
    string SystemPrompt,
    string UserText,
    IReadOnlyList<AiImageFrame> Images,
    int MaxTokens = 2000);

// Erreur publique du client IA : message propre, jamais la cle d'API
public sealed class AiApiException : Exception
{
    public AiApiException(string message, bool retryable = false) : base(message) => Retryable = retryable;
    public bool Retryable { get; }
}

// Analyse d'une competence retournee par l'IA (score borne 0-100, confiance 0-1)
public sealed record AiSkillAnalysis(
    IReadOnlyList<string> Observations,
    int? Score,
    double? Confidence)
{
    public static AiSkillAnalysis Empty => new([], null, null);
}

// Moment cle propose par l'IA (position en secondes dans le clip)
public sealed record AiKeyMoment(double TimeSec, string Description);

// Resultat type de l'analyse (meme si la reponse brute est conservee en base)
public sealed record VideoAnalysisResult(
    string Summary,
    AiSkillAnalysis Dribbling,
    AiSkillAnalysis Passing,
    AiSkillAnalysis Positioning,
    AiSkillAnalysis Defending,
    IReadOnlyList<string> Strengths,
    IReadOnlyList<string> Improvements,
    IReadOnlyList<AiKeyMoment> KeyMoments,
    IReadOnlyList<string> Caveats);

// Vue d'une analyse enregistree, avec son resultat parse si elle est terminee
public sealed record VideoAnalysisInfo(
    Guid Id,
    Guid ClipId,
    DateTime GeneratedAt,
    string Model,
    Domain.Enums.VideoAnalysisStatus Status,
    string Summary,
    int FramesCount,
    bool IsDemo,
    string? ErrorMessage,
    VideoAnalysisResult? Result);

// Reponse IA inexploitable (JSON absent, tronque ou invalide)
public sealed class VideoAnalysisParseException : Exception
{
    public VideoAnalysisParseException(string message) : base(message) { }
}

// Cles des reglages IA par utilisateur (AppSetting) et valeurs par defaut
public static class AiSettingKeys
{
    public const string Model = "Ai.Model";
    public const string DefaultModel = "claude-sonnet-5-5";
    public const string PrivacyAccepted = "Ai.PrivacyAccepted";
    public const string DemoMode = "Ai.DemoMode";
    public const string FrameIntervalSec = "Ai.FrameIntervalSec";
    public const double DefaultFrameIntervalSec = 4.0;
}
