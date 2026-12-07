namespace Vision.Application.Models;

// Fournisseur de publication choisi dans l'assistant (YouTube en 20b)
public sealed record YouTubeUploadRequest(
    string FilePath,
    string Title,
    string Description,
    string PrivacyStatus = "private");

// Resultat d'un envoi YouTube termine
public sealed record YouTubeUploadResult(string VideoId, string VideoUrl);

// Erreur publique de l'envoi YouTube : message propre, jamais de jeton
public sealed class YouTubeApiException : Exception
{
    public YouTubeApiException(string message, bool retryable = false, int statusCode = 0) : base(message)
    {
        Retryable = retryable;
        StatusCode = statusCode;
    }

    public bool Retryable { get; }
    public int StatusCode { get; }
}
