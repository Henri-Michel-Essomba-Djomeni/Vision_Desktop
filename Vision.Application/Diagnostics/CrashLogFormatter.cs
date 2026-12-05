using System.Text;

namespace Vision.Application.Diagnostics;

// Met en forme une exception pour le journal de plantage
public static class CrashLogFormatter
{
    public static string Format(DateTime timestamp, Exception exception, string? context = null)
    {
        var sb = new StringBuilder();
        sb.AppendLine("===== Vision — plantage =====");
        sb.AppendLine($"Date    : {timestamp:yyyy-MM-dd}");
        sb.AppendLine($"Heure   : {timestamp:HH:mm:ss.fff}");
        if (!string.IsNullOrWhiteSpace(context))
            sb.AppendLine($"Contexte: {context.Trim()}");

        AppendException(sb, exception, null);

        int depth = 1;
        foreach (var inner in InnerExceptions(exception))
            AppendException(sb, inner, depth++);

        return sb.ToString();
    }

    private static void AppendException(StringBuilder sb, Exception exception, int? innerNumber)
    {
        if (innerNumber is not null)
        {
            sb.AppendLine();
            sb.AppendLine($"--- Exception interne #{innerNumber} ---");
        }

        sb.AppendLine($"Type    : {exception.GetType().FullName}");
        sb.AppendLine($"Message : {exception.Message}");
        sb.AppendLine("Pile    :");
        sb.AppendLine(string.IsNullOrWhiteSpace(exception.StackTrace)
            ? "(pile non disponible)"
            : exception.StackTrace);
    }

    // Parcourt toutes les exceptions internes, y compris celles d'un AggregateException
    private static IEnumerable<Exception> InnerExceptions(Exception exception)
    {
        IEnumerable<Exception> children = exception is AggregateException aggregate
            ? aggregate.InnerExceptions
            : exception.InnerException is { } inner
                ? new[] { inner }
                : Array.Empty<Exception>();

        foreach (var child in children)
        {
            yield return child;
            foreach (var nested in InnerExceptions(child)) yield return nested;
        }
    }
}
