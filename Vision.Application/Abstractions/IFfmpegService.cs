namespace Vision.Application.Abstractions;

// Erreur lisible renvoyee par le service FFmpeg (jamais de sortie brute complete)
public sealed class FfmpegException : Exception
{
    public FfmpegException(string message) : base(message) { }
}

// Acces aux executables ffmpeg/ffprobe : resolution du chemin, duree,
// miniature et decoupe re-encodee, avec delai maximal et annulation.
public interface IFfmpegService
{
    Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default);
    Task<string?> GetExecutablePathAsync(CancellationToken cancellationToken = default);
    Task<double?> GetDurationAsync(string filePath, CancellationToken cancellationToken = default);
    Task CreateThumbnailAsync(string inputPath, string outputPath, double atSeconds,
        CancellationToken cancellationToken = default);
    // Image JPEG redimensionnee (largeur max 1024) destinee au modele IA
    Task ExtractFrameAsync(string inputPath, string outputPath, double atSeconds,
        CancellationToken cancellationToken = default);
    Task CutAsync(string inputPath, string outputPath, double startSec, double endSec,
        IProgress<double>? progress = null, CancellationToken cancellationToken = default);
    Task ConvertToMp4Async(string inputPath, string outputPath,
        IProgress<double>? progress = null, CancellationToken cancellationToken = default);
}
