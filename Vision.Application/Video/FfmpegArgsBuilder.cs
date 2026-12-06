using System.Globalization;

namespace Vision.Application.Video;

// Construction pure des arguments ffmpeg/ffprobe (testable sans executable).
// Tous les chemins sont toujours entre guillemets (espaces pris en charge).
public static class FfmpegArgsBuilder
{
    // Decoupe en re-encodage libx264 + aac (compatible avec MediaElement)
    public static string BuildCutArgs(string inputPath, string outputPath, double startSec, double endSec)
    {
        var duration = Math.Max(0.1, endSec - startSec);
        return $"-y -ss {Fmt(startSec)} -i {Quote(inputPath)} -t {Fmt(duration)} " +
               $"-c:v libx264 -preset medium -c:a aac -movflags +faststart {Quote(outputPath)}";
    }

    // Conversion complete vers MP4 H.264/AAC (codec illisible dans le lecteur)
    public static string BuildConvertArgs(string inputPath, string outputPath) =>
        $"-y -i {Quote(inputPath)} -c:v libx264 -preset medium -c:a aac -movflags +faststart {Quote(outputPath)}";

    // Une image a t secondes (miniature)
    public static string BuildThumbnailArgs(string inputPath, string outputPath, double atSeconds) =>
        $"-y -ss {Fmt(atSeconds)} -i {Quote(inputPath)} -frames:v 1 -q:v 3 {Quote(outputPath)}";

    // Lecture de la duree avec ffprobe (format cle=valeur simple)
    public static string BuildProbeArgs(string inputPath) =>
        $"-v error -show_entries format=duration -of default=noprint_wrappers=1:nokey=1 {Quote(inputPath)}";

    // Informations de flux relues dans la sortie de `ffmpeg -i` (repli sans ffprobe)
    public static string BuildInfoArgs(string inputPath) =>
        $"-hide_banner -i {Quote(inputPath)}";

    // Image JPEG pour l'IA : instant donne, largeur max 1024, qualite environ 80
    public static string BuildExtractFrameArgs(string inputPath, string outputPath,
        double atSeconds, int maxWidth = 1024)
    {
        var width = Math.Max(16, maxWidth);
        return $"-y -ss {Fmt(atSeconds)} -i {Quote(inputPath)} -frames:v 1 " +
               $"-vf scale='min({width},iw)':-2 -q:v 5 {Quote(outputPath)}";
    }

    public static string Quote(string path) =>
        "\"" + path.Replace("\"", "\\\"", StringComparison.Ordinal) + "\"";

    // Secondes avec point decimal invariant (12.5, jamais 12,5)
    public static string Fmt(double seconds) =>
        Math.Max(0, seconds).ToString("0.###", CultureInfo.InvariantCulture);
}
