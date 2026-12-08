using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Vision.Application.Models;

namespace Vision.Desktop.Controls;

// Calendrier d'activite facon GitHub : colonnes = semaines, lignes = jours
// (lundi en haut), 5 niveaux de vert, dessine directement dans OnRender
public class ActivityHeatmap : FrameworkElement
{
    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");
    private const double Cell = 11;
    private const double Gap = 2;
    private const double Step = Cell + Gap;
    private const double OriginX = 6;
    private const double OriginY = 24;

    private static readonly Color[] LevelColors =
    [
        Color.FromRgb(0x2B, 0x2F, 0x36),
        Color.FromRgb(0x0E, 0x44, 0x29),
        Color.FromRgb(0x00, 0x6D, 0x32),
        Color.FromRgb(0x26, 0xA6, 0x41),
        Color.FromRgb(0x39, 0xD3, 0x53)
    ];

    public static readonly DependencyProperty DaysProperty = DependencyProperty.Register(
        nameof(Days), typeof(IReadOnlyList<ActivityDayInfo>), typeof(ActivityHeatmap),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<ActivityDayInfo>? Days
    {
        get => (IReadOnlyList<ActivityDayInfo>?)GetValue(DaysProperty);
        set => SetValue(DaysProperty, value);
    }

    public ActivityHeatmap()
    {
        MouseMove += OnMouseMove;
        MouseLeave += OnMouseLeave;
    }

    protected override Size MeasureOverride(Size a) =>
        new(double.IsInfinity(a.Width) ? 760 : a.Width,
            double.IsInfinity(a.Height) ? 140 : a.Height);

    private static Brush Res(string key, Brush fallback) =>
        System.Windows.Application.Current?.TryFindResource(key) as Brush ?? fallback;

    private static DateTime MondayOf(DateTime date) =>
        date.Date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

    private static int LevelOf(ActivityDayInfo day) =>
        day.Intensity <= 0 ? 0 : Math.Min(4, day.Intensity);

    protected override void OnRender(DrawingContext dc)
    {
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var muted = Res("Brush.TextMuted", Brushes.Gray);
        var typeface = new Typeface(new FontFamily("Inter, Segoe UI Variable, Segoe UI"),
            FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        FormattedText T(string s, double size) =>
            new(s, Fr, FlowDirection.LeftToRight, typeface, size, muted, dpi);

        var days = Days;
        if (days == null || days.Count == 0)
        {
            var msg = T("Aucune activité sur la période", 13);
            dc.DrawText(msg, new Point(8, 8));
            return;
        }

        var from = days[0].Date;
        var to = days[^1].Date;
        var byDate = days.ToDictionary(d => d.Date.Date);
        var startMonday = MondayOf(from);
        var weeks = (int)Math.Ceiling(((to - startMonday).Days + 1) / 7.0);

        // Libelles des mois au-dessus des colonnes ou le mois commence
        var labels = new HashSet<int>();
        for (var w = 0; w < weeks; w++)
        {
            var monday = startMonday.AddDays(w * 7);
            var firstInColumn = monday < from ? from : monday;
            if (firstInColumn.Day == 1 || w == 0)
            {
                if (labels.Add(firstInColumn.Month))
                {
                    var text = T(Fr.DateTimeFormat.GetMonthName(firstInColumn.Month)[..3] + ".", 10);
                    dc.DrawText(text, new Point(OriginX + w * Step, 4));
                }
            }
        }

        // Cellules : lignes lundi..dimanche
        for (var w = 0; w < weeks; w++)
        {
            for (var row = 0; row < 7; row++)
            {
                var date = startMonday.AddDays(w * 7 + row);
                if (date < from || date > to) continue;
                var level = byDate.TryGetValue(date, out var info) ? LevelOf(info) : 0;
                var rect = new Rect(OriginX + w * Step, OriginY + row * Step, Cell, Cell);
                dc.DrawRoundedRectangle(new SolidColorBrush(LevelColors[level]), null, rect, 2, 2);
            }
        }

        // Legende Moins / Plus
        double legendY = OriginY + 7 * Step + 6;
        double legendX = OriginX + weeks * Step + 10;
        var less = T("Moins", 10);
        dc.DrawText(less, new Point(legendX, legendY - 2));
        legendX += less.Width + 6;
        for (var level = 0; level < LevelColors.Length; level++)
        {
            var rect = new Rect(legendX, legendY, Cell, Cell);
            dc.DrawRoundedRectangle(new SolidColorBrush(LevelColors[level]), null, rect, 2, 2);
            legendX += Step;
        }
        var more = T("Plus", 10);
        dc.DrawText(more, new Point(legendX + 2, legendY - 2));
    }

    // Infobulle au survol : "12 mars : 1 match, +1,2 niveau"
    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        var days = Days;
        if (days == null || days.Count == 0)
        {
            ToolTip = null;
            return;
        }

        var point = e.GetPosition(this);
        var from = days[0].Date;
        var to = days[^1].Date;
        var startMonday = MondayOf(from);
        var col = (int)Math.Floor((point.X - OriginX) / Step);
        var row = (int)Math.Floor((point.Y - OriginY) / Step);
        if (col < 0 || row is < 0 or > 6)
        {
            ToolTip = null;
            return;
        }

        var date = startMonday.AddDays(col * 7 + row);
        if (date < from || date > to)
        {
            ToolTip = null;
            return;
        }

        var info = days.FirstOrDefault(d => d.Date.Date == date);
        ToolTip = FormatDay(date, info);
    }

    private void OnMouseLeave(object sender, MouseEventArgs e) => ToolTip = null;

    private static string FormatDay(DateTime date, ActivityDayInfo? info)
    {
        var label = date.ToString("d MMMM", Fr);
        if (info == null || (info.Matches == 0 && info.Evaluations == 0 && Math.Abs(info.ScoreDelta) < 0.05))
            return $"{label} : aucune activité";

        var parts = new List<string>();
        if (info.Matches > 0)
            parts.Add(info.Matches == 1 ? "1 match" : $"{info.Matches} matchs");
        if (info.Evaluations > 0)
            parts.Add(info.Evaluations == 1 ? "1 évaluation" : $"{info.Evaluations} évaluations");
        if (Math.Abs(info.ScoreDelta) >= 0.05)
            parts.Add($"niveau {info.ScoreDelta.ToString("+0.0;-0.0", Fr)}");
        return $"{label} : {string.Join(", ", parts)}";
    }
}
