using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Desktop.ViewModels;

namespace Vision.Desktop.Controls;

// Justification structuree en cartes : resume, points forts/faibles avec barres
// comparatives, age/potentiel, style, alertes et conclusion. Largeur totale
// disponible, hauteur necessaire (defilement de la page uniquement).
public partial class JustificationPanel : UserControl
{
    private static readonly CultureInfo Fr = Labels.Culture;

    public static readonly DependencyProperty ItemsProperty = DependencyProperty.Register(
        nameof(Items), typeof(IReadOnlyList<JustificationItem>), typeof(JustificationPanel),
        new PropertyMetadata(null, (sender, _) => ((JustificationPanel)sender).Rebuild()));
    public static readonly DependencyProperty TalentScoreProperty = DependencyProperty.Register(
        nameof(TalentScore), typeof(double), typeof(JustificationPanel),
        new PropertyMetadata(0.0, (sender, _) => ((JustificationPanel)sender).Rebuild()));
    public static readonly DependencyProperty CurrentAbilityProperty = DependencyProperty.Register(
        nameof(CurrentAbility), typeof(double), typeof(JustificationPanel),
        new PropertyMetadata(0.0, (sender, _) => ((JustificationPanel)sender).Rebuild()));
    public static readonly DependencyProperty PotentialProperty = DependencyProperty.Register(
        nameof(Potential), typeof(double), typeof(JustificationPanel),
        new PropertyMetadata(0.0, (sender, _) => ((JustificationPanel)sender).Rebuild()));
    public static readonly DependencyProperty PerformanceProperty = DependencyProperty.Register(
        nameof(Performance), typeof(double), typeof(JustificationPanel),
        new PropertyMetadata(0.0, (sender, _) => ((JustificationPanel)sender).Rebuild()));
    public static readonly DependencyProperty HasPerformanceProperty = DependencyProperty.Register(
        nameof(HasPerformance), typeof(bool), typeof(JustificationPanel),
        new PropertyMetadata(false, (sender, _) => ((JustificationPanel)sender).Rebuild()));
    public static readonly DependencyProperty RecommendationTextProperty = DependencyProperty.Register(
        nameof(RecommendationText), typeof(string), typeof(JustificationPanel),
        new PropertyMetadata("", (sender, _) => ((JustificationPanel)sender).Rebuild()));
    public static readonly DependencyProperty RecommendationKindProperty = DependencyProperty.Register(
        nameof(RecommendationKind), typeof(BadgeKind), typeof(JustificationPanel),
        new PropertyMetadata(BadgeKind.Neutral, (sender, _) => ((JustificationPanel)sender).Rebuild()));
    public static readonly DependencyProperty TrendPointsProperty = DependencyProperty.Register(
        nameof(TrendPoints), typeof(IReadOnlyList<TrendPoint>), typeof(JustificationPanel),
        new PropertyMetadata(null, (sender, _) => ((JustificationPanel)sender).Rebuild()));
    // Section en cours de lecture vocale (nom de JustificationSection), vide sinon
    public static readonly DependencyProperty HighlightedSectionKeyProperty = DependencyProperty.Register(
        nameof(HighlightedSectionKey), typeof(string), typeof(JustificationPanel),
        new PropertyMetadata("", (sender, _) => ((JustificationPanel)sender).Rebuild()));

    public IReadOnlyList<JustificationItem>? Items { get => (IReadOnlyList<JustificationItem>?)GetValue(ItemsProperty); set => SetValue(ItemsProperty, value); }
    public double TalentScore { get => (double)GetValue(TalentScoreProperty); set => SetValue(TalentScoreProperty, value); }
    public double CurrentAbility { get => (double)GetValue(CurrentAbilityProperty); set => SetValue(CurrentAbilityProperty, value); }
    public double Potential { get => (double)GetValue(PotentialProperty); set => SetValue(PotentialProperty, value); }
    public double Performance { get => (double)GetValue(PerformanceProperty); set => SetValue(PerformanceProperty, value); }
    public bool HasPerformance { get => (bool)GetValue(HasPerformanceProperty); set => SetValue(HasPerformanceProperty, value); }
    public string RecommendationText { get => (string)GetValue(RecommendationTextProperty); set => SetValue(RecommendationTextProperty, value); }
    public BadgeKind RecommendationKind { get => (BadgeKind)GetValue(RecommendationKindProperty); set => SetValue(RecommendationKindProperty, value); }
    public IReadOnlyList<TrendPoint>? TrendPoints { get => (IReadOnlyList<TrendPoint>?)GetValue(TrendPointsProperty); set => SetValue(TrendPointsProperty, value); }
    public string HighlightedSectionKey { get => (string)GetValue(HighlightedSectionKeyProperty); set => SetValue(HighlightedSectionKeyProperty, value); }

    public JustificationPanel()
    {
        InitializeComponent();
        Loaded += (_, _) => Rebuild();
    }

    // ===== Construction des sections =====

    private void Rebuild()
    {
        if (Root == null) return;
        Root.Children.Clear();

        var items = Items ?? Array.Empty<JustificationItem>();
        var groups = new Dictionary<JustificationSection, List<JustificationItem>>();
        foreach (var item in items)
        {
            var section = JustificationBuilder.SectionOf(item);
            if (!groups.TryGetValue(section, out var list)) groups[section] = list = [];
            list.Add(item);
        }
        List<JustificationItem> Of(JustificationSection s) => groups.TryGetValue(s, out var l) ? l : [];

        if (items.Count == 0 && TalentScore <= 0)
        {
            Root.Children.Add(Card(BodyText("Aucune justification disponible.")));
            return;
        }

        Root.Children.Add(BuildSummary(Of(JustificationSection.Summary)));
        AddSection(JustificationSection.Strengths, "Points forts", "✔", BadgeKind.Success,
            () => Of(JustificationSection.Strengths).Select(i => BuildAttributeCard(i, true)));
        AddSection(JustificationSection.Weaknesses, "Points faibles", "⚠", BadgeKind.Warning,
            () => Of(JustificationSection.Weaknesses).Select(i => BuildAttributeCard(i, false)));
        AddSection(JustificationSection.Potential, "Âge et potentiel", "ℹ", BadgeKind.Info,
            () => Of(JustificationSection.Potential).Select(BuildPotentialItem));
        AddStyleSection(Of(JustificationSection.Style));
        AddSection(JustificationSection.Warnings, "Alertes", "⚠", BadgeKind.Warning,
            () => Of(JustificationSection.Warnings).Select(BuildWarningCard));
        AddConclusionSection(Of(JustificationSection.Conclusion));
    }

    private void AddSection(JustificationSection section, string title, string glyph, BadgeKind kind,
        Func<IEnumerable<UIElement>> buildCards)
    {
        var cards = buildCards().ToList();
        if (cards.Count == 0) return;
        var card = Card();
        Highlight(card, section);
        card.Child = SectionStack(title, glyph, kind, cards);
        Root.Children.Add(card);
    }

    private StackPanel SectionStack(string title, string glyph, BadgeKind kind, IEnumerable<UIElement> cards)
    {
        var stack = new StackPanel();
        stack.Children.Add(SectionTitle(title, glyph, kind));
        foreach (var card in cards) stack.Children.Add(card);
        return stack;
    }

    // a) Resume : grand score colore + trois mini-chiffres + interpretation
    private UIElement BuildSummary(List<JustificationItem> summaryItems)
    {
        var card = Card();
        Highlight(card, JustificationSection.Summary);
        var stack = new StackPanel();
        stack.Children.Add(SectionTitle("Résumé", "ℹ", BadgeKind.Info));

        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.VerticalAlignment = VerticalAlignment.Center;

        var scoreStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var big = new TextBlock
        {
            Text = $"{N0(TalentScore)}/100",
            FontSize = 40,
            FontWeight = FontWeights.Bold,
            Foreground = TextBrushFor(Mappers.ScoreKind(TalentScore))
        };
        scoreStack.Children.Add(big);
        scoreStack.Children.Add(new TextBlock
        {
            Text = Mappers.ScoreText(TalentScore),
            Style = CaptionStyle(),
            Margin = new Thickness(2, 0, 0, 0)
        });
        header.Children.Add(scoreStack);

        var minis = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        minis.Children.Add(MiniNumber("Niveau", HasScore(CurrentAbility) ? N0(CurrentAbility) : "—", Mappers.ScoreKind(CurrentAbility)));
        minis.Children.Add(MiniNumber("Potentiel", HasScore(Potential) ? N0(Potential) : "—", Mappers.ScoreKind(Potential)));
        minis.Children.Add(MiniNumber("Performance", HasPerformance ? N0(Performance) : "—",
            HasPerformance ? Mappers.ScoreKind(Performance) : BadgeKind.Neutral));
        Grid.SetColumn(minis, 2);
        header.Children.Add(minis);
        stack.Children.Add(header);

        var interpretation = summaryItems.FirstOrDefault()?.Detail
                             ?? summaryItems.FirstOrDefault()?.Text;
        if (!string.IsNullOrWhiteSpace(interpretation))
            stack.Children.Add(new TextBlock
            {
                Text = interpretation,
                FontSize = 14,
                LineHeight = 21,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 12, 0, 0)
            });

        card.Child = stack;
        return card;
    }

    private UIElement MiniNumber(string label, string value, BadgeKind kind)
    {
        var stack = new StackPanel { Margin = new Thickness(0, 0, 28, 0) };
        stack.Children.Add(new TextBlock { Text = value, FontSize = 24, FontWeight = FontWeights.Bold, Foreground = TextBrushFor(kind) });
        stack.Children.Add(new TextBlock { Text = label, Style = CaptionStyle(), Margin = new Thickness(0, 2, 0, 0) });
        return stack;
    }

    // b/c) Point fort ou faible : nom, valeur en 28 px, pastille de delta, barres comparatives
    private UIElement BuildAttributeCard(JustificationItem item, bool strength)
    {
        var accent = strength ? BadgeKind.Success : BadgeKind.Warning;
        var border = new Border
        {
            Background = BrushRes("Brush.Surface2"),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14, 12, 14, 12),
            Margin = new Thickness(0, 0, 0, 10)
        };
        var stack = new StackPanel();
        border.Child = stack;

        if (string.IsNullOrWhiteSpace(item.Title) || string.IsNullOrWhiteSpace(item.Value))
        {
            stack.Children.Add(InlineGlyph(item.Text, strength ? "✔" : "⚠", accent));
            return border;
        }

        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        left.Children.Add(Glyph(strength ? "✔" : "⚠", accent, 15));
        left.Children.Add(new TextBlock
        {
            Text = item.Title,
            FontSize = 15,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0)
        });
        header.Children.Add(left);

        var valueBlock = new TextBlock
        {
            Text = item.Value,
            FontSize = 28,
            FontWeight = FontWeights.Bold,
            Foreground = TextBrushFor(accent),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(16, 0, 12, 0)
        };
        Grid.SetColumn(valueBlock, 1);
        header.Children.Add(valueBlock);

        if (!string.IsNullOrWhiteSpace(item.Delta))
        {
            var pill = new Badge
            {
                Text = DeltaPillText(item),
                Kind = accent,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(pill, 2);
            header.Children.Add(pill);
        }
        stack.Children.Add(header);

        if (double.TryParse(item.Value, NumberStyles.Any, Fr, out var playerValue) ||
            double.TryParse(item.Value, NumberStyles.Any, CultureInfo.InvariantCulture, out playerValue))
        {
            stack.Children.Add(CompareRow("Joueur", playerValue, Mappers.BrushFor(accent), null));
            if (item.PeerValue.HasValue)
                stack.Children.Add(CompareRow("Moyenne du poste", item.PeerValue.Value,
                    BrushRes("Brush.TextMuted"), N0(item.PeerValue.Value)));
        }
        return border;
    }

    private static string DeltaPillText(JustificationItem item)
    {
        var detail = item.Detail?.Trim() ?? "";
        const string prefix = "par rapport à ";
        if (detail.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            detail = detail[prefix.Length..];
        return string.IsNullOrWhiteSpace(detail) ? item.Delta! : $"{item.Delta} vs {detail}";
    }

    // Barre proportionnelle joueur (ou moyenne) sur une echelle 0-100
    private UIElement CompareRow(string label, double value, Brush fill, string? rightText)
    {
        var grid = new Grid { Margin = new Thickness(0, 10, 0, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(118) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        if (rightText != null) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var caption = new TextBlock { Text = label, Style = CaptionStyle(), VerticalAlignment = VerticalAlignment.Center };
        grid.Children.Add(caption);

        var clamped = Math.Clamp(value, 0, 100);
        var track = new Border
        {
            Height = 8,
            CornerRadius = new CornerRadius(4),
            Background = BrushRes("Brush.Background"),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(track, 1);
        grid.Children.Add(track);

        var fillGrid = new Grid { VerticalAlignment = VerticalAlignment.Center };
        fillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.01, clamped), GridUnitType.Star) });
        fillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.01, 100 - clamped), GridUnitType.Star) });
        var fillBorder = new Border { Height = 8, CornerRadius = new CornerRadius(4), Background = fill };
        fillGrid.Children.Add(fillBorder);
        Grid.SetColumn(fillGrid, 1);
        grid.Children.Add(fillGrid);

        if (rightText != null)
        {
            var right = new TextBlock
            {
                Text = rightText, FontSize = 12, FontWeight = FontWeights.SemiBold,
                Foreground = BrushRes("Brush.Text"), Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(right, 2);
            grid.Children.Add(right);
        }
        return grid;
    }

    // d) Age et potentiel : marge, fleche de tendance et mini-courbe des evaluations
    private UIElement BuildPotentialItem(JustificationItem item)
    {
        var stack = new StackPanel { Margin = new Thickness(0, 0, 0, 6) };

        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.Children.Add(new TextBlock
        {
            Text = item.Title ?? "Âge et potentiel",
            FontSize = 15, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center
        });
        if (!string.IsNullOrWhiteSpace(item.Value))
        {
            var value = new TextBlock
            {
                Text = item.Value, FontSize = 20, FontWeight = FontWeights.Bold,
                Foreground = TextBrushFor(BadgeKind.Info), VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(value, 1);
            header.Children.Add(value);
        }
        stack.Children.Add(header);

        if (!string.IsNullOrWhiteSpace(item.Delta))
        {
            var delta = item.Delta.Trim();
            var arrowKind = delta.StartsWith("↑") ? BadgeKind.Success
                : delta.StartsWith("↓") ? BadgeKind.Danger
                : BadgeKind.Neutral;
            stack.Children.Add(new TextBlock
            {
                Text = delta, FontSize = 15, FontWeight = FontWeights.SemiBold,
                Foreground = TextBrushFor(arrowKind), Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap
            });
        }

        var text = !string.IsNullOrWhiteSpace(item.Detail) ? item.Detail : item.Text;
        if (!string.IsNullOrWhiteSpace(text))
            stack.Children.Add(new TextBlock
            {
                Text = text, FontSize = 14, LineHeight = 21, TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 6, 0, 0)
            });

        if (TrendPoints is { Count: >= 2 })
        {
            stack.Children.Add(new TrendChart
            {
                Points = TrendPoints, Height = 150, Margin = new Thickness(0, 12, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Stretch
            });
        }
        else if (TrendPoints is { Count: 1 })
        {
            stack.Children.Add(new TextBlock
            {
                Text = "Une seule évaluation disponible : la tendance sera calculée dès la prochaine évaluation.",
                Style = CaptionStyle(), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0)
            });
        }
        return stack;
    }

    // e) Style de jeu : badge + phrase complete
    private void AddStyleSection(List<JustificationItem> styleItems)
    {
        if (styleItems.Count == 0) return;
        var stack = new StackPanel();
        stack.Children.Add(SectionTitle("Style de jeu", "ℹ", BadgeKind.Info));
        foreach (var item in styleItems)
        {
            var label = !string.IsNullOrWhiteSpace(item.Value) ? item.Value
                : item.Text.Replace("Style de jeu : ", "").TrimEnd('.');
            stack.Children.Add(new Badge { Text = label, Kind = BadgeKind.Info, Margin = new Thickness(0, 0, 0, 8) });
            if (!string.Equals(item.Text, label, StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(item.Text))
                stack.Children.Add(new TextBlock
                {
                    Text = item.Text, FontSize = 14, LineHeight = 21, TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 0, 6)
                });
        }
        var card = Card();
        Highlight(card, JustificationSection.Style);
        card.Child = stack;
        Root.Children.Add(card);
    }

    // f) Alertes : cartes a bordure coloree avec icone
    private UIElement BuildWarningCard(JustificationItem item)
    {
        var title = item.Title ?? FirstSentence(item.Text);
        var isDanger = title.Contains("Risque", StringComparison.OrdinalIgnoreCase)
                       || title.Contains("Blessure active", StringComparison.OrdinalIgnoreCase);
        var kind = isDanger ? BadgeKind.Danger : BadgeKind.Warning;

        var border = new Border
        {
            BorderBrush = Mappers.BrushFor(kind),
            BorderThickness = new Thickness(2),
            Background = BrushRes("Brush.Surface2"),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14, 12, 14, 12),
            Margin = new Thickness(0, 0, 0, 10)
        };
        var stack = new StackPanel();
        border.Child = stack;

        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var glyph = Glyph("⚠", kind, 18);
        header.Children.Add(glyph);
        var titleBlock = new TextBlock
        {
            Text = title, FontSize = 15, FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0),
            TextWrapping = TextWrapping.Wrap
        };
        Grid.SetColumn(titleBlock, 1);
        header.Children.Add(titleBlock);
        if (!string.IsNullOrWhiteSpace(item.Value))
        {
            var value = new TextBlock
            {
                Text = item.Value, FontSize = 18, FontWeight = FontWeights.Bold,
                Foreground = TextBrushFor(kind), VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(14, 0, 0, 0)
            };
            Grid.SetColumn(value, 2);
            header.Children.Add(value);
        }
        stack.Children.Add(header);

        var text = !string.IsNullOrWhiteSpace(item.Detail) ? item.Detail : item.Text;
        if (!string.IsNullOrWhiteSpace(text) && !string.Equals(text, title, StringComparison.Ordinal))
            stack.Children.Add(new TextBlock
            {
                Text = text, FontSize = 14, LineHeight = 21, TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 8, 0, 0)
            });
        return border;
    }

    // g) Conclusion : badge de recommandation + regle declenchee en une phrase lisible
    private void AddConclusionSection(List<JustificationItem> conclusionItems)
    {
        if (conclusionItems.Count == 0) return;
        var item = conclusionItems[0];
        var stack = new StackPanel();
        stack.Children.Add(SectionTitle("Conclusion", "ℹ", BadgeKind.Info));

        var recoText = !string.IsNullOrWhiteSpace(RecommendationText) ? RecommendationText : item.Value;
        if (!string.IsNullOrWhiteSpace(recoText))
            stack.Children.Add(new Badge
            {
                Text = recoText,
                Kind = !string.IsNullOrWhiteSpace(RecommendationText) ? RecommendationKind : BadgeKind.Info,
                Margin = new Thickness(0, 0, 0, 10)
            });

        var text = !string.IsNullOrWhiteSpace(item.Detail) ? item.Detail : item.Text;
        if (!string.IsNullOrWhiteSpace(text))
            stack.Children.Add(new TextBlock
            {
                Text = text, FontSize = 14, LineHeight = 21, TextWrapping = TextWrapping.Wrap
            });

        var card = Card();
        Highlight(card, JustificationSection.Conclusion);
        card.Child = stack;
        Root.Children.Add(card);
    }

    // ===== Helpers visuels =====

    // Bordure accent sur la section en cours de lecture vocale
    private void Highlight(Border card, JustificationSection section)
    {
        if (!string.Equals(HighlightedSectionKey, section.ToString(), StringComparison.OrdinalIgnoreCase))
            return;
        card.BorderBrush = BrushRes("Brush.Accent");
        card.BorderThickness = new Thickness(2);
    }

    private Border Card(UIElement? content = null)
    {
        var border = new Border();
        if (TryFindResource("CardStyle") is Style style) border.Style = style;
        else
        {
            border.Background = BrushRes("Brush.Surface");
            border.BorderBrush = BrushRes("Brush.Border");
            border.BorderThickness = new Thickness(1);
            border.CornerRadius = new CornerRadius(12);
            border.Padding = new Thickness(18);
        }
        border.Margin = new Thickness(0, 0, 0, 16);
        border.HorizontalAlignment = HorizontalAlignment.Stretch;
        if (content != null) border.Child = content;
        return border;
    }

    private UIElement SectionTitle(string title, string glyph, BadgeKind kind)
    {
        var stack = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
        stack.Children.Add(Glyph(glyph, kind, 16));
        stack.Children.Add(new TextBlock
        {
            Text = title, FontSize = 17, FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0)
        });
        return stack;
    }

    private UIElement InlineGlyph(string text, string glyph, BadgeKind kind)
    {
        var stack = new StackPanel { Orientation = Orientation.Horizontal };
        stack.Children.Add(Glyph(glyph, kind, 15));
        stack.Children.Add(new TextBlock
        {
            Text = text, FontSize = 14, LineHeight = 21, TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center
        });
        return stack;
    }

    private static TextBlock BodyText(string text) => new()
    {
        Text = text, FontSize = 14, LineHeight = 21, TextWrapping = TextWrapping.Wrap
    };

    private TextBlock Glyph(string glyph, BadgeKind kind, double size) => new()
    {
        Text = glyph,
        FontFamily = new FontFamily("Segoe UI Symbol"),
        FontSize = size,
        Foreground = TextBrushFor(kind),
        VerticalAlignment = VerticalAlignment.Center
    };

    private Style CaptionStyle()
    {
        if (TryFindResource("Caption") is Style style) return style;
        return new Style(typeof(TextBlock)) { Setters = { new Setter(ForegroundProperty, BrushRes("Brush.TextMuted")) } };
    }

    private Brush BrushRes(string key) =>
        TryFindResource(key) as Brush
        ?? System.Windows.Application.Current?.TryFindResource(key) as Brush
        ?? Brushes.Gray;

    // Textes colores clairs alignes sur le Badge (contraste eleve sur fond sombre)
    private static Brush TextBrushFor(BadgeKind kind)
    {
        var hex = kind switch
        {
            BadgeKind.Success => "#4ADE80",
            BadgeKind.Warning => "#FBBF24",
            BadgeKind.Danger => "#F87171",
            BadgeKind.Info => "#93C5FD",
            BadgeKind.InfoLight => "#BFDBFE",
            _ => "#D2DCEE"
        };
        return (Brush)new BrushConverter().ConvertFromString(hex)!;
    }

    private static string N0(double value) =>
        Math.Round(value, MidpointRounding.AwayFromZero).ToString("0", Fr);

    private static bool HasScore(double value) => value > 0;

    private static string FirstSentence(string text)
    {
        var index = text.IndexOf('.');
        return index > 0 ? text[..index] : text;
    }
}
