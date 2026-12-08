using System.Globalization;
using System.Security;
using System.Text;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Vision.Application.Abstractions;
using Vision.Application.Scoring;
using Vision.Application.Security;
using Vision.Application.Tactics;
using Vision.Domain.Entities;
using Vision.Domain.Enums;
using Vision.Infrastructure.Data;
using Vision.Infrastructure.Security;

namespace Vision.Infrastructure.Services;

// Export PDF d'une composition : terrain dessine (SVG), titulaires,
// remplacants, consignes, date et adversaire
public sealed class TacticsExportService : ITacticsExportService
{
    private static readonly CultureInfo Fr = Labels.Culture;
    private readonly IDbContextFactory<VisionDbContext> _factory;
    private readonly ICurrentUserContext _user;
    private readonly IAuditLogService? _audit;

    static TacticsExportService() => QuestPDF.Settings.License = LicenseType.Community;

    public TacticsExportService(IDbContextFactory<VisionDbContext> factory, ICurrentUserContext user,
        IAuditLogService? audit = null)
    {
        _factory = factory;
        _user = user;
        _audit = audit;
    }

    public async Task ExportPdfAsync(Guid lineupId, string path,
        CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsureAuthenticated(_user);
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var lineup = await db.Lineups.AsNoTracking()
            .Include(l => l.CreatedBy)
            .Include(l => l.Slots).ThenInclude(s => s.Player)
            .FirstOrDefaultAsync(l => l.Id == lineupId, cancellationToken)
            ?? throw new InvalidOperationException("Composition introuvable.");
        EnsureCanView(lineup);

        var formation = FormationLibrary.Get(lineup.FormationCode);
        var generatedAt = DateTime.Now;
        var svg = BuildPitchSvg(lineup);

        Document.Create(container => container.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(40);
            page.Content().Column(col =>
            {
                col.Item().Text(lineup.Name).FontSize(20).Bold();
                var subtitle = $"Formation {formation.Label}";
                if (!string.IsNullOrWhiteSpace(lineup.Opponent)) subtitle += $" · contre {lineup.Opponent}";
                if (lineup.MatchDate.HasValue) subtitle += $" · match le {lineup.MatchDate.Value:dd/MM/yyyy}";
                col.Item().PaddingTop(4).Text(subtitle).FontSize(12);
                col.Item().PaddingTop(2)
                    .Text($"Statut : {StatusLabel(lineup.Status)}"
                          + (lineup.PublishedAt.HasValue ? $" · publiée le {lineup.PublishedAt.Value:dd/MM/yyyy}" : ""))
                    .FontSize(10).FontColor(Colors.Grey.Darken1);

                col.Item().PaddingTop(14).Svg(svg).FitWidth();

                col.Item().PaddingTop(16).Text("Titulaires").FontSize(14).Bold();
                foreach (var slot in lineup.Slots.Where(s => s.IsStarter).OrderBy(s => s.SlotIndex))
                    col.Item().PaddingTop(3).Text(LineFor(slot)).FontSize(11);

                col.Item().PaddingTop(14).Text("Remplaçants").FontSize(14).Bold();
                var bench = lineup.Slots.Where(s => !s.IsStarter).OrderBy(s => s.SlotIndex).ToList();
                if (bench.Count == 0)
                    col.Item().PaddingTop(3).Text("Aucun remplaçant défini.").FontSize(11);
                foreach (var slot in bench)
                    col.Item().PaddingTop(3).Text(LineFor(slot)).FontSize(11);

                if (!string.IsNullOrWhiteSpace(lineup.Notes))
                {
                    col.Item().PaddingTop(14).Text("Notes").FontSize(14).Bold();
                    col.Item().PaddingTop(3).Text(lineup.Notes).FontSize(11);
                }

                col.Item().PaddingTop(16).Text(
                    $"Document Vision · généré le {generatedAt.ToString("dd/MM/yyyy 'à' HH:mm", Fr)}")
                    .FontSize(8).FontColor(Colors.Grey.Darken1);
            });
            page.Footer().AlignCenter().Text(t =>
            {
                t.Span("Vision · page ");
                t.CurrentPageNumber();
                t.Span(" / ");
                t.TotalPages();
            });
        })).GeneratePdf(path);

        if (_audit != null)
            await _audit.LogAsync(_user.UserId, "ExportLineupPdf", "Lineup", lineup.Id.ToString());
    }

    private static string LineFor(LineupSlot slot)
    {
        var name = slot.Player?.FullName ?? "— poste libre —";
        var line = $"{Labels.Position(slot.SlotPosition)} : {name}";
        if (slot.IsCaptain) line += " (capitaine)";
        if (!string.IsNullOrWhiteSpace(slot.Instruction)) line += $" — {slot.Instruction}";
        return line;
    }

    private static string StatusLabel(LineupStatus status) => status switch
    {
        LineupStatus.Published => "Publiée",
        LineupStatus.Proposal => "Proposition",
        _ => "Brouillon"
    };

    private void EnsureCanView(Lineup lineup)
    {
        bool allowed;
        if (_user.Role == UserRole.Player)
            allowed = lineup.Status == LineupStatus.Published
                      && _user.PlayerId.HasValue
                      && lineup.Slots.Any(s => s.PlayerId == _user.PlayerId.Value);
        else if (_user.Role is UserRole.Admin or UserRole.HeadCoach)
            allowed = true;
        else if (_user.Can(Permission.ManageTactics))
            allowed = lineup.CreatedById == _user.UserId || lineup.Status == LineupStatus.Published;
        else
            allowed = lineup.Status == LineupStatus.Published;

        if (!allowed)
            throw new UnauthorizedAccessException("Accès refusé à cette composition.");
    }

    // Terrain SVG 900x600 : gardien en bas (les Y du domaine ont le gardien en bas)
    internal static string BuildPitchSvg(Lineup lineup)
    {
        var svg = new StringBuilder();
        svg.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 900 600\">");
        svg.Append("<rect x=\"0\" y=\"0\" width=\"900\" height=\"600\" fill=\"#14532D\"/>");
        svg.Append("<rect x=\"14\" y=\"14\" width=\"872\" height=\"572\" fill=\"none\" stroke=\"#FFFFFF\" stroke-width=\"3\"/>");
        svg.Append("<line x1=\"14\" y1=\"300\" x2=\"886\" y2=\"300\" stroke=\"#FFFFFF\" stroke-width=\"3\"/>");
        svg.Append("<circle cx=\"450\" cy=\"300\" r=\"70\" fill=\"none\" stroke=\"#FFFFFF\" stroke-width=\"3\"/>");
        svg.Append("<rect x=\"250\" y=\"14\" width=\"400\" height=\"96\" fill=\"none\" stroke=\"#FFFFFF\" stroke-width=\"3\"/>");
        svg.Append("<rect x=\"250\" y=\"490\" width=\"400\" height=\"96\" fill=\"none\" stroke=\"#FFFFFF\" stroke-width=\"3\"/>");

        foreach (var slot in lineup.Slots.OrderBy(s => s.SlotIndex))
        {
            if (!slot.IsStarter) continue;
            var cx = slot.X * 900;
            var cy = (1 - slot.Y) * 600;
            var hasPlayer = slot.PlayerId.HasValue;
            var fill = slot.IsCaptain ? "#F59E0B" : hasPlayer ? "#F8FAFC" : "#334155";
            svg.Append(
                $"<circle cx=\"{Num(cx)}\" cy=\"{Num(cy)}\" r=\"27\" fill=\"{fill}\" " +
                $"stroke=\"#0F172A\" stroke-width=\"2\"{(hasPlayer ? "" : " stroke-dasharray=\"5 4\"")}/>");
            var initials = hasPlayer ? Initials(slot.Player?.FullName ?? "?") : (slot.SlotIndex + 1).ToString();
            svg.Append(
                $"<text x=\"{Num(cx)}\" y=\"{Num(cy + 6)}\" text-anchor=\"middle\" " +
                $"font-family=\"Arial\" font-size=\"17\" font-weight=\"bold\" " +
                $"fill=\"{(hasPlayer ? "#0F172A" : "#CBD5E1")}\">{SecurityElement.Escape(initials)}</text>");
            if (slot.IsCaptain)
                svg.Append(
                    $"<text x=\"{Num(cx + 24)}\" y=\"{Num(cy - 18)}\" text-anchor=\"middle\" " +
                    $"font-family=\"Arial\" font-size=\"16\" fill=\"#FDE68A\">★</text>");
        }

        svg.Append("</svg>");
        return svg.ToString();
    }

    private static string Num(double value) => value.ToString("0", CultureInfo.InvariantCulture);

    private static string Initials(string fullName)
    {
        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return "?";
        return parts.Length == 1
            ? parts[0][..1].ToUpperInvariant()
            : (parts[0][..1] + parts[^1][..1]).ToUpperInvariant();
    }
}
