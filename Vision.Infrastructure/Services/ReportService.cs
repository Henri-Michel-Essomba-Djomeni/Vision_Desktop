using System.Globalization;
using CsvHelper;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Application.Security;
using Vision.Domain.Enums;
using Vision.Infrastructure.Security;

namespace Vision.Infrastructure.Services;

// Genere la fiche PDF et l'export CSV (cahier des charges §8.10)
public class ReportService : IReportService
{
    private static readonly CultureInfo Fr = Labels.Culture;
    private readonly IPlayerService _players;
    private readonly ICurrentUserContext _user;
    private readonly IAuditLogService _audit;

    static ReportService() => QuestPDF.Settings.License = LicenseType.Community;

    public ReportService(IPlayerService players, ICurrentUserContext user, IAuditLogService audit)
    {
        _players = players;
        _user = user;
        _audit = audit;
    }

    public async Task ExportPlayerPdfAsync(Guid playerId, string path, byte[]? radarPng, string author)
    {
        AccessGuard.EnsureAuthenticated(_user);
        var data = await _players.GetProfileAsync(playerId);
        if (data == null) throw new InvalidOperationException("Joueur introuvable.");

        var p = data.Player;
        var s = data.Score;
        var stats = p.MatchStats;
        var minutes = stats.Sum(m => m.MinutesPlayed);
        var generatedAt = DateTime.Now;

        Document.Create(container => container.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(1.2f, Unit.Centimetre);
            page.PageColor(Colors.White);
            page.DefaultTextStyle(x => x.FontSize(9.5f).FontColor(Colors.Grey.Darken4));

            page.Header().Row(row =>
            {
                row.RelativeItem().Column(col =>
                {
                    col.Item().Text("VISION").FontSize(20).Bold().FontColor(Colors.Green.Darken1);
                    col.Item().Text("Fiche de suivi · rapport généré automatiquement")
                        .FontSize(9).FontColor(Colors.Grey.Darken1);
                });
                row.ConstantItem(220).AlignRight().Column(col =>
                {
                    col.Item().Text($"Édité le {generatedAt.ToString("dd/MM/yyyy HH:mm", Fr)}").FontSize(9);
                    col.Item().Text($"Par {Author(author)}").FontSize(9).FontColor(Colors.Grey.Darken1);
                });
            });

            page.Content().PaddingTop(14).Column(col =>
            {
                col.Item().Text(p.FullName).FontSize(17).Bold().FontColor(Colors.Grey.Darken3);
                col.Item().Text($"{Labels.Position(p.PrimaryPosition)} · {data.ClubName} · {p.Age(DateTime.Today)} ans")
                    .FontSize(10).FontColor(Colors.Grey.Darken1);

                Section(col, "Identité", body =>
                {
                    TwoColumns(body,
                        ("Poste", Labels.Position(p.PrimaryPosition)),
                        ("Club", data.ClubName),
                        ("Âge", $"{p.Age(DateTime.Today)} ans"),
                        ("Taille / poids", $"{p.HeightCm} cm · {p.WeightKg} kg"),
                        ("Pied", p.PreferredFoot switch { Foot.Left => "Gauche", Foot.Right => "Droit", _ => "Les deux" }),
                        ("Nationalité", string.IsNullOrWhiteSpace(p.Nationality) ? "—" : p.Nationality));
                    TwoColumns(body,
                        ("Statut", p.Status.ToString()),
                        ("Fin de contrat", data.ContractEnd?.ToString("dd/MM/yyyy", Fr) ?? "Aucun contrat"),
                        ("Profil", Labels.Profile(s.Profile)),
                        ("Style de jeu", string.IsNullOrWhiteSpace(s.Archetype) ? "—" : s.Archetype),
                        ("Recommandation", Labels.Recommendation(s.Recommendation)),
                        ("Confiance", $"{Math.Round(s.Confidence * 100)} %"));
                });

                Section(col, "Évaluation", body =>
                {
                    body.Item().Row(row =>
                    {
                        void Card(string label, string value) => row.RelativeItem()
                            .Background(Colors.Blue.Lighten4).Padding(8).Column(c =>
                            {
                                c.Item().Text(label).FontSize(8).SemiBold().FontColor(Colors.Blue.Darken2);
                                c.Item().Text(value).FontSize(16).Bold().FontColor(Colors.Grey.Darken3);
                            });
                        Card("Niveau", s.CurrentAbility.ToString("0.0", Fr));
                        Card("Potentiel", s.Potential.ToString("0.0", Fr));
                        Card("Performance", s.Performance?.ToString("0.0", Fr) ?? "—");
                        Card("Talent global", s.TalentScore.ToString("0.0", Fr));
                    });
                    body.Item().PaddingTop(6).Text(
                        $"Risque de blessure : {RiskText(s.RiskLevel)} ({s.InjuryRisk.ToString("0.0", Fr)})");
                });

                if (radarPng is { Length: > 0 })
                {
                    Section(col, "Radar des attributs", body =>
                        body.Item().AlignCenter().Width(380).Image(radarPng).FitWidth());
                }

                Section(col, "Justification", body =>
                {
                    if (s.Justification.Count == 0)
                    {
                        body.Item().Text("Aucune justification disponible.");
                    }
                    else
                    {
                        foreach (var item in s.Justification)
                        {
                            body.Item().Row(r =>
                            {
                                r.ConstantItem(14).Text(Marker(item.Kind)).FontColor(MarkerColor(item.Kind));
                                r.RelativeItem().Text(item.Text);
                            });
                        }
                    }
                });

                Section(col, "Statistiques", body =>
                {
                    TwoColumns(body,
                        ("Matchs enregistrés", stats.Count.ToString()),
                        ("Minutes jouées", minutes.ToString()),
                        ("Buts", stats.Sum(m => m.Goals).ToString()),
                        ("Passes décisives", stats.Sum(m => m.Assists).ToString()),
                        ("Buts / 90", Per90(stats.Sum(m => m.Goals), minutes).ToString("0.00", Fr)),
                        ("Passes déc. / 90", Per90(stats.Sum(m => m.Assists), minutes).ToString("0.00", Fr)));
                    TwoColumns(body,
                        ("Évaluations", p.Evaluations.Count.ToString()),
                        ("Étapes de carrière", p.CareerEntries.Count.ToString()),
                        ("Contrats", p.Contracts.Count.ToString()),
                        ("Objectifs", p.Goals.Count.ToString()),
                        ("Blessures", p.Injuries.Count.ToString()),
                        ("Notes", p.Notes.Count.ToString()));
                });

                col.Item().PaddingTop(16).BorderTop(1).PaddingTop(6)
                    .Text($"Document Vision · généré le {generatedAt.ToString("dd/MM/yyyy 'à' HH:mm", Fr)} par {Author(author)}")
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

        await _audit.LogAsync(_user.UserId, "ExportPdf", "Player", playerId.ToString());
    }

    public Task ExportPlayersCsvAsync(IEnumerable<PlayerListItem> players, string path)
    {
        // CsvHelper 34 : options immuables et fabrique ToFile (separateur ; pour Excel FR)
        var options = CsvWriterOptions.Default with
        {
            Separator = ';',
            WriteByteOrderMark = true,
            FormatProvider = CultureInfo.InvariantCulture
        };

        using var csv = CsvWriter.ToFile(path, options);

        csv.WriteField("Nom");
        csv.WriteField("Age");
        csv.WriteField("Poste");
        csv.WriteField("Club");
        csv.WriteField("Pied");
        csv.WriteField("Score de talent");
        csv.WriteField("Profil");
        csv.WriteField("Statut");
        csv.EndRecord();

        foreach (var p in players)
        {
            csv.WriteField(p.FullName);
            csv.WriteField(p.Age);
            csv.WriteField(Labels.Position(p.Position));
            csv.WriteField(p.ClubName);
            csv.WriteField(p.Foot switch { Foot.Left => "Gauche", Foot.Right => "Droit", _ => "Les deux" });
            csv.WriteField(p.TalentScore.ToString("0.0", CultureInfo.InvariantCulture));
            csv.WriteField(Labels.Profile(p.Profile));
            csv.WriteField(p.Status.ToString());
            csv.EndRecord();
        }
        csv.Flush();
        return Task.CompletedTask;
    }

    private static void Section(ColumnDescriptor col, string title, Action<ColumnDescriptor> body)
    {
        col.Item().PaddingTop(14).Text(title).FontSize(12).SemiBold().FontColor(Colors.Green.Darken1);
        body(col);
    }

    private static void Field(RowDescriptor row, string label, string value)
    {
        row.RelativeItem().Column(col =>
        {
            col.Item().Text(label).FontSize(8).SemiBold().FontColor(Colors.Grey.Darken1);
            col.Item().Text(string.IsNullOrWhiteSpace(value) ? "—" : value);
        });
    }

    private static void TwoColumns(ColumnDescriptor col, params (string Label, string Value)[] fields)
    {
        for (int i = 0; i < fields.Length; i += 2)
        {
            col.Item().PaddingBottom(5).Row(row =>
            {
                Field(row, fields[i].Label, fields[i].Value);
                if (i + 1 < fields.Length) Field(row, fields[i + 1].Label, fields[i + 1].Value);
                else row.RelativeItem();
            });
        }
    }

    private static double Per90(int total, int minutes) => minutes <= 0 ? 0 : total * 90.0 / minutes;
    private static string Author(string author) => string.IsNullOrWhiteSpace(author) ? "Système" : author.Trim();
    private static string RiskText(RiskLevel r) => r switch
        { RiskLevel.High => "Élevé", RiskLevel.Moderate => "Modéré", _ => "Faible" };
    private static string Marker(JustificationKind kind) => kind switch
    {
        JustificationKind.Positive => "+", JustificationKind.Warning => "!", JustificationKind.Info => "i", _ => "•"
    };
    private static string MarkerColor(JustificationKind kind) => kind switch
    {
        JustificationKind.Positive => "#16A34A", JustificationKind.Warning => "#D97706", _ => "#6B7280"
    };
}
