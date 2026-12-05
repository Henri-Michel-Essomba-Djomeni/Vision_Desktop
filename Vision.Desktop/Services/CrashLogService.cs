using System.IO;
using System.Text;
using Vision.Application.Diagnostics;

namespace Vision.Desktop.Services;

// Ecrit les plantages dans %LocalAppData%\Vision\logs\crash-AAAA-MM-JJ.log
public static class CrashLogService
{
    private static readonly object Gate = new();

    public static string LogDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vision", "logs");

    // Retourne le chemin du journal, ou null si l'ecriture a echoue
    public static string? TryWrite(Exception exception, string context, DateTime? timestamp = null)
    {
        try
        {
            var now = timestamp ?? DateTime.Now;
            Directory.CreateDirectory(LogDirectory);
            var path = Path.Combine(LogDirectory, $"crash-{now:yyyy-MM-dd}.log");
            var text = CrashLogFormatter.Format(now, exception, context);

            lock (Gate)
                File.AppendAllText(path, text + Environment.NewLine, Encoding.UTF8);

            return path;
        }
        catch
        {
            // Le journal ne doit jamais provoquer un second plantage
            return null;
        }
    }
}
