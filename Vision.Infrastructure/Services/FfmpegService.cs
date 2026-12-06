using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Vision.Application.Abstractions;
using Vision.Application.Security;
using Vision.Application.Video;

namespace Vision.Infrastructure.Services;

// Execution ffmpeg/ffprobe : resolution (reglage utilisateur Ffmpeg.Path,
// dossier tools/ffmpeg a cote de l'executable, puis PATH), delai maximal
// de 5 minutes, annulation et erreurs lisibles en francais.
public sealed class FfmpegService : IFfmpegService
{
    public const string PathSettingKey = "ffmpeg.path";
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(5);

    public const string NotFoundMessage =
        "FFmpeg introuvable sur ce poste. Installez-le avec la commande « winget install Gyan.FFmpeg », " +
        "placez-le dans le dossier tools\\ffmpeg à côté de l'application, ou renseignez son chemin dans les réglages.";

    private readonly ICurrentUserContext _user;
    private readonly IAppSettingService _appSettings;
    private readonly string _baseDirectory;
    private string? _resolved;
    private bool _resolvedTried;

    public FfmpegService(ICurrentUserContext user, IAppSettingService appSettings, string? baseDirectory = null)
    {
        _user = user;
        _appSettings = appSettings;
        _baseDirectory = baseDirectory ?? AppContext.BaseDirectory;
    }

    public async Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default) =>
        await ResolveAsync(cancellationToken) != null;

    public Task<string?> GetExecutablePathAsync(CancellationToken cancellationToken = default) =>
        ResolveAsync(cancellationToken);

    public async Task<double?> GetDurationAsync(string filePath, CancellationToken cancellationToken = default)
    {
        var ffmpeg = await ResolveAsync(cancellationToken);
        if (ffmpeg == null) return null;
        try
        {
            var ffprobe = Sibling(ffmpeg, "ffprobe");
            if (ffprobe != null)
            {
                var probe = await RunAsync(ffprobe, FfmpegArgsBuilder.BuildProbeArgs(filePath), cancellationToken);
                var seconds = ParseDurationValue(probe.Stdout);
                if (seconds.HasValue) return seconds;
            }

            // Repli : duree affichee par `ffmpeg -i` dans la sortie d'erreur
            var info = await RunAsync(ffmpeg, FfmpegArgsBuilder.BuildInfoArgs(filePath), cancellationToken);
            return ParseDurationText(info.Stderr);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch
        {
            return null; // duree indicative : l'import reste possible sans elle
        }
    }

    public async Task CreateThumbnailAsync(string inputPath, string outputPath, double atSeconds,
        CancellationToken cancellationToken = default)
    {
        var ffmpeg = await RequireAsync(cancellationToken);
        var result = await RunAsync(ffmpeg,
            FfmpegArgsBuilder.BuildThumbnailArgs(inputPath, outputPath, atSeconds), cancellationToken);
        if (result.ExitCode != 0)
            throw new FfmpegException("La création de la miniature a échoué : " + Tail(result.Stderr));
    }

    public async Task ExtractFrameAsync(string inputPath, string outputPath, double atSeconds,
        CancellationToken cancellationToken = default)
    {
        var ffmpeg = await RequireAsync(cancellationToken);
        var result = await RunAsync(ffmpeg,
            FfmpegArgsBuilder.BuildExtractFrameArgs(inputPath, outputPath, atSeconds), cancellationToken);
        if (result.ExitCode != 0)
            throw new FfmpegException("L'extraction d'image a échoué : " + Tail(result.Stderr));
    }

    public async Task CutAsync(string inputPath, string outputPath, double startSec, double endSec,
        IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        var ffmpeg = await RequireAsync(cancellationToken);
        var total = Math.Max(0.1, endSec - startSec);
        var result = await RunAsync(ffmpeg,
            FfmpegArgsBuilder.BuildCutArgs(inputPath, outputPath, startSec, endSec),
            cancellationToken, progress, total);
        if (result.ExitCode != 0)
            throw new FfmpegException("La découpe a échoué : " + Tail(result.Stderr));
        progress?.Report(100);
    }

    public async Task ConvertToMp4Async(string inputPath, string outputPath,
        IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        var ffmpeg = await RequireAsync(cancellationToken);
        var total = await GetDurationAsync(inputPath, cancellationToken) ?? 0;
        var result = await RunAsync(ffmpeg,
            FfmpegArgsBuilder.BuildConvertArgs(inputPath, outputPath),
            cancellationToken, progress, total);
        if (result.ExitCode != 0)
            throw new FfmpegException("La conversion a échoué : " + Tail(result.Stderr));
        progress?.Report(100);
    }

    // ===== Resolution de l'executable =====

    private async Task<string?> RequireAsync(CancellationToken cancellationToken) =>
        await ResolveAsync(cancellationToken) ?? throw new FfmpegException(NotFoundMessage);

    private async Task<string?> ResolveAsync(CancellationToken cancellationToken)
    {
        if (_resolvedTried) return _resolved;
        _resolvedTried = true;

        var exeName = OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg";

        // 1. Reglage utilisateur Ffmpeg.Path (fichier executable ou dossier)
        try
        {
            if (_user.UserId != Guid.Empty)
            {
                var configured = await _appSettings.GetAsync(_user.UserId, PathSettingKey, cancellationToken);
                var found = AsExecutable(configured, exeName);
                if (found != null) return _resolved = found;
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch { /* reglages illisibles : on continue la resolution */ }

        // 2. Dossier tools/ffmpeg a cote de l'executable
        var tools = AsExecutable(Path.Combine(_baseDirectory, "tools", "ffmpeg"), exeName);
        if (tools != null) return _resolved = tools;

        // 3. PATH systeme
        var pathVar = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var dir in pathVar.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = AsExecutable(dir.Trim(), exeName);
            if (candidate != null) return _resolved = candidate;
        }
        return _resolved = null;
    }

    private static string? AsExecutable(string? pathOrDir, string exeName)
    {
        if (string.IsNullOrWhiteSpace(pathOrDir)) return null;
        try
        {
            if (File.Exists(pathOrDir)) return Path.GetFullPath(pathOrDir);
            var inDir = Path.Combine(pathOrDir, exeName);
            return File.Exists(inDir) ? Path.GetFullPath(inDir) : null;
        }
        catch { return null; }
    }

    private static string? Sibling(string ffmpegPath, string baseName)
    {
        var dir = Path.GetDirectoryName(ffmpegPath);
        if (string.IsNullOrEmpty(dir)) return null;
        var ext = Path.GetExtension(ffmpegPath);
        var candidate = Path.Combine(dir, baseName + ext);
        return File.Exists(candidate) ? candidate : null;
    }

    // ===== Execution des processus =====

    private sealed record ProcessResult(int ExitCode, string Stdout, string Stderr);

    private static async Task<ProcessResult> RunAsync(string executable, string arguments,
        CancellationToken cancellationToken, IProgress<double>? progress = null, double totalSeconds = 0)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);

        var psi = new ProcessStartInfo
        {
            FileName = executable,
            Arguments = arguments,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        using var process = new Process { StartInfo = psi };
        var stdout = new StringBuilder();
        var stderr = new StringBuilder();
        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data != null) { lock (stdout) stdout.AppendLine(e.Data); }
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data == null) return;
            lock (stderr)
            {
                stderr.AppendLine(e.Data);
                if (stderr.Length > 16384) stderr.Remove(0, stderr.Length - 8192);
            }
            if (progress != null && totalSeconds > 0)
            {
                var parsed = ParseProgressTime(e.Data);
                if (parsed.HasValue)
                    progress.Report(Math.Clamp(parsed.Value / totalSeconds * 100, 0, 100));
            }
        };

        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        using var killRegistration = timeout.Token.Register(() =>
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
            catch { /* processus deja termine */ }
        });

        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new FfmpegException("Délai dépassé (5 minutes) : l'opération FFmpeg a été arrêtée.");
        }
        return new ProcessResult(process.ExitCode, stdout.ToString(), stderr.ToString());
    }

    private static string Tail(string stderr)
    {
        var lines = stderr.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var tail = string.Join(" ", lines.TakeLast(3));
        return tail.Length > 300 ? tail[^300..] : tail;
    }

    private static double? ParseDurationValue(string output)
    {
        foreach (var line in output.Split('\n'))
        {
            if (double.TryParse(line.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var value))
                return value;
        }
        return null;
    }

    private static double? ParseDurationText(string stderr)
    {
        var match = Regex.Match(stderr, @"Duration:\s*(\d+):(\d+):([\d.]+)", RegexOptions.CultureInvariant);
        if (!match.Success) return null;
        return int.Parse(match.Groups[1].Value) * 3600
             + int.Parse(match.Groups[2].Value) * 60
             + double.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture);
    }

    private static double? ParseProgressTime(string line)
    {
        var match = Regex.Match(line, @"time=(\d+):(\d+):([\d.]+)", RegexOptions.CultureInvariant);
        if (!match.Success) return null;
        return int.Parse(match.Groups[1].Value) * 3600
             + int.Parse(match.Groups[2].Value) * 60
             + double.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture);
    }
}
