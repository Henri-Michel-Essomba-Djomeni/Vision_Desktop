using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

namespace Vision.Tests;

// Garde-fous statiques (regles 21 et 22) : aucun DisplayMemberPath dans les XAML,
// aucun TextBox lie a ViewModelBase.Title, aucun champ de saisie nomme _title.
public sealed class StaticUiGuardTests
{
    private static string DesktopDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 10 && dir != null; i++)
        {
            var candidate = Path.Combine(dir.FullName, "Vision.Desktop");
            if (Directory.Exists(Path.Combine(candidate, "Views")))
                return candidate;
            dir = dir.Parent;
        }
        throw new InvalidOperationException("Dossier Vision.Desktop introuvable depuis " + AppContext.BaseDirectory);
    }

    private static IReadOnlyList<string> XamlFiles() =>
        Directory.GetFiles(DesktopDir(), "*.xaml", SearchOption.AllDirectories)
            .Where(path => !path.Contains(@"\bin\") && !path.Contains(@"\obj\"))
            .ToList();

    [Fact]
    public void NoComboBoxUsesDisplayMemberPath()
    {
        var offenders = XamlFiles()
            .Where(path => File.ReadAllText(path).Contains("DisplayMemberPath"))
            .Select(Path.GetFileName)
            .ToList();

        offenders.Should().BeEmpty(
            "DisplayMemberPath est interdit avec le style global (regle 21) : {0}",
            string.Join(", ", offenders));
    }

    [Fact]
    public void NoTextBoxBindsToWindowTitle()
    {
        var pattern = new Regex(@"<TextBox\b[^>]*?Text=""\{Binding Title\b");
        var offenders = XamlFiles()
            .Where(path => pattern.IsMatch(File.ReadAllText(path)))
            .Select(Path.GetFileName)
            .ToList();

        offenders.Should().BeEmpty(
            "Un TextBox ne doit jamais etre lie a ViewModelBase.Title (regle 22) : {0}",
            string.Join(", ", offenders));
    }

    [Fact]
    public void NoFormViewModelDeclaresTitleInputField()
    {
        var viewModelsDir = Path.Combine(DesktopDir(), "ViewModels");
        var offenders = Directory.GetFiles(viewModelsDir, "*.cs")
            .Where(path => !path.EndsWith("ViewModelBase.cs"))
            .Where(path => File.ReadAllText(path).Contains("private string _title"))
            .Select(Path.GetFileName)
            .ToList();

        offenders.Should().BeEmpty(
            "Les champs de saisie ne doivent jamais reutiliser _title (regle 22) : {0}",
            string.Join(", ", offenders));
    }

    [Fact]
    public void ListsDeclareAnItemTemplate()
    {
        var offenders = XamlFiles()
            .Where(path =>
            {
                var content = File.ReadAllText(path);
                var hasList = content.Contains("<ListBox") || content.Contains("<ListView");
                return hasList && !content.Contains("ItemTemplate");
            })
            .Select(Path.GetFileName)
            .ToList();

        offenders.Should().BeEmpty(
            "Toute liste sans ItemTemplate afficherait des objets bruts : {0}",
            string.Join(", ", offenders));
    }
}
