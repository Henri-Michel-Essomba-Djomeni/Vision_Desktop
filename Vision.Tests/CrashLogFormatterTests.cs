using FluentAssertions;
using Vision.Application.Diagnostics;

namespace Vision.Tests;

// Tests du formateur du journal de plantage
public class CrashLogFormatterTests
{
    private static Exception Captured()
    {
        try { throw new InvalidOperationException("boom"); }
        catch (Exception ex) { return ex; }
    }

    [Fact]
    public void LeJournalContientDateHeureTypeMessageEtPile()
    {
        var timestamp = new DateTime(2026, 12, 5, 14, 30, 12, 456);
        var text = CrashLogFormatter.Format(timestamp, Captured());

        text.Should().Contain("2026-12-05");
        text.Should().Contain("14:30:12.456");
        text.Should().Contain(typeof(InvalidOperationException).FullName!);
        text.Should().Contain("boom");
        text.Should().Contain("Pile");
        // La pile doit contenir le nom de la methode qui a leve l'exception
        text.Should().Contain(nameof(Captured));
    }

    [Fact]
    public void LeContexteEstEcritQuandIlEstFourni()
    {
        var text = CrashLogFormatter.Format(DateTime.Now, Captured(), "Démarrage de l'application");
        text.Should().Contain("Démarrage de l'application");
    }

    [Fact]
    public void LeContexteEstOmisQuandIlEstVide()
    {
        var text = CrashLogFormatter.Format(DateTime.Now, Captured(), "   ");
        text.Should().NotContain("Contexte:");
    }

    [Fact]
    public void LesExceptionsInternesSontEcritesRecursivement()
    {
        var root = new InvalidOperationException("externe",
            new ArgumentException("interne",
                new FormatException("profonde")));

        var text = CrashLogFormatter.Format(DateTime.Now, root);

        text.Should().Contain("externe");
        text.Should().Contain("Exception interne #1");
        text.Should().Contain("interne");
        text.Should().Contain("Exception interne #2");
        text.Should().Contain("profonde");
    }

    [Fact]
    public void ToutesLesExceptionsDUnAggregateExceptionSontEcrites()
    {
        var aggregate = new AggregateException("agrégat",
            new InvalidOperationException("premiere"),
            new ArgumentException("deuxieme"));

        var text = CrashLogFormatter.Format(DateTime.Now, aggregate);

        text.Should().Contain("premiere");
        text.Should().Contain("deuxieme");
    }

    [Fact]
    public void UneExceptionSansPileResteLisible()
    {
        var text = CrashLogFormatter.Format(DateTime.Now, new Exception("sans pile"));
        text.Should().Contain("(pile non disponible)");
    }
}
