using Vision.Application.Models;

namespace Vision.Application.Abstractions;

// Envoi YouTube Data v3 en protocole resumable, avec progression et annulation.
public interface IYouTubeUploadService
{
    Task<YouTubeUploadResult> UploadAsync(YouTubeUploadRequest request, IProgress<double>? progress = null,
        CancellationToken cancellationToken = default);
}
