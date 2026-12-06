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

                // Justification structuree par sections, puis synthese en un paragraphe
                if (s.Justification.Count == 0)
                {
                    Section(col, "Justification", body => body.Item().Text("Aucune justification disponible."));
                }
                else
                {
                    List<JustificationItem> Of(JustificationSection section) =>
                        s.Justification.Where(j => JustificationBuilder.SectionOf(j) == section).ToList();

                    // Resume : grand score colore + interpretation
                    var summary = Of(JustificationSection.Summary).FirstOrDefault();
                    SectionColored(col, "Résumé", "#2563EB", body =>
                    {
                        body.Item().Row(row =>
                        {
                            row.ConstantItem(140).Column(c =>
                            {
                                c.Item().Text(N0(s.TalentScore)).FontSize(28).Bold().FontColor(ScoreColorHex(s.TalentScore));
                                c.Item().Text("Score global /100").FontSize(8).FontColor(Colors.Grey.Darken1);
                            });
                            void Mini(string label, string value) => row.RelativeItem().Column(c =>
                            {
                                c.Item().Text(value).FontSize(16).Bold().FontColor(Colors.Grey.Darken3);
                                c.Item().Text(label).FontSize(8).FontColor(Colors.Grey.Darken1);
                            });
                            Mini("Niveau", N0(s.CurrentAbility));
                            Mini("Potentiel", N0(s.Potential));
                            Mini("Performance", s.Performance is null ? "—" : N0(s.Performance.Value));
                        });
                        var interpretation = summary?.Detail ?? summary?.Text;
                        if (!string.IsNullOrWhiteSpace(interpretation))
                            body.Item().PaddingTop(4).Text(interpretation);
                    });

                    // Points forts (vert) et points faibles (orange) : valeur en gros + barres comparatives
                    foreach (var (section, title, marker, color) in new[]
                    {
                        (JustificationSection.Strengths, "Points forts", "+", "#16A34A"),
                        (JustificationSection.Weaknesses, "Points faibles", "!", "#D97706")
                    })
                    {
                        var items = Of(section);
                        if (items.Count == 0) continue;
                        SectionColored(col, title, color, body =>
                        {
                            foreach (var item in items)
                            {
                                if (string.IsNullOrWhiteSpace(item.Title) || string.IsNullOrWhiteSpace(item.Value))
                                {
                                    body.Item().PaddingBottom(4).Row(r =>
                                    {
                                        r.ConstantItem(14).Text(marker).FontColor(color);
                                        r.RelativeItem().Text(item.Text);
                                    });
                                    continue;
                                }

                                body.Item().PaddingBottom(8).Column(c =>
                                {
                                    c.Item().Row(r =>
                                    {
                                        r.ConstantItem(14).Text(marker).FontColor(color);
                                        r.RelativeItem().Column(cc =>
                                        {
                                            cc.Item().Text(item.Title).FontSize(11).SemiBold();
                                            if (!string.IsNullOrWhiteSpace(item.Delta))
                                                cc.Item().Text(DeltaPillText(item)).FontSize(9).FontColor(color);
                                        });
                                        r.ConstantItem(54).AlignRight().Text(item.Value).FontSize(20).Bold().FontColor(color);
                                    });
                                    if (TryParseScore(item.Value, out var playerValue))
                                    {
                                        c.Item().PaddingTop(3).Row(r =>
                                        {
                                            r.RelativeItem((float)Math.Max(0.5, playerValue)).Background(color).Height(7);
                                            r.RelativeItem((float)Math.Max(0.5, 100 - playerValue)).Background(Colors.Grey.Lighten2).Height(7);
                                        });
                                        if (item.PeerValue.HasValue)
                                        {
                                            var peer = item.PeerValue.Value;
                                            c.Item().PaddingTop(2).Row(r =>
                                            {
                                                r.RelativeItem((float)Math.Max(0.5, peer)).Background(Colors.Grey.Medium).Height(5);
                                                r.RelativeItem((float)Math.Max(0.5, 100 - peer)).Background(Colors.Grey.Lighten2).Height(5);
                                            });
                                            c.Item().PaddingTop(2).Text($"Joueur vs moyenne du poste ({N0(peer)})")
                                                .FontSize(8).FontColor(Colors.Grey.Darken1);
                                        }
                                    }
                                });
                            }
                        });
                    }

                    // Age et potentiel : marge, fleche de tendance, phrase complete
                    var potential = Of(JustificationSection.Potential);
                    if (potential.Count > 0)
                    {
                        SectionColored(col, "Âge et potentiel", "#2563EB", body =>
                        {
                            foreach (var item in potential)
                            {
                                body.Item().PaddingBottom(4).Row(r =>
                                {
                                    r.ConstantItem(14).Text("i").FontColor("#2563EB");
                                    r.RelativeItem().Column(cc =>
                                    {
                                        var heading = string.Join(" : ", new[] { item.Title, item.Value }
                                            .Where(x => !string.IsNullOrWhiteSpace(x)));
                                        if (!string.IsNullOrWhiteSpace(heading))
                                            cc.Item().Text(heading).FontSize(11).SemiBold();
                                        if (!string.IsNullOrWhiteSpace(item.Delta))
                                            cc.Item().Text(item.Delta).FontSize(10).SemiBold()
                                                .FontColor(ArrowColorHex(item.Delta));
                                        cc.Item().Text(item.Detail ?? item.Text);
                                    });
                                });
                            }
                        });
                    }

                    // Style de jeu
                    var style = Of(JustificationSection.Style);
                    if (style.Count > 0)
                    {
                        SectionColored(col, "Style de jeu", "#2563EB", body =>
                        {
                            foreach (var item in style)
                                body.Item().Text(item.Text).FontSize(10.5f);
                        });
                    }

                    // Alertes : encadres colores selon le risque
                    var warnings = Of(JustificationSection.Warnings);
                    if (warnings.Count > 0)
                    {
                        SectionColored(col, "Alertes", "#DC2626", body =>
                        {
                            foreach (var item in warnings)
                            {
                                var title = item.Title ?? item.Text;
                                var danger = title.Contains("Risque", StringComparison.OrdinalIgnoreCase)
                                             || title.Contains("Blessure active", StringComparison.OrdinalIgnoreCase);
                                var color = danger ? "#DC2626" : "#D97706";
                                body.Item().PaddingBottom(6).Border(1).BorderColor(color)
                                    .Background(danger ? "#FEF2F2" : "#FFFBEB").Padding(8).Column(c =>
                                    {
                                        c.Item().Row(r =>
                                        {
                                            r.ConstantItem(14).Text("!").FontColor(color);
                                            r.RelativeItem().Text(title).FontSize(11).SemiBold();
                                            if (!string.IsNullOrWhiteSpace(item.Value))
                                                r.ConstantItem(80).AlignRight().Text(item.Value).FontSize(12).Bold().FontColor(color);
                                        });
                                        var text = item.Detail ?? item.Text;
                                        if (!string.Equals(text, title, StringComparison.Ordinal))
                                            c.Item().PaddingTop(2).Text(text).FontSize(9.5f);
                                    });
                            }
                        });
                    }

                    // Conclusion : recommandation en evidence
                    var conclusion = Of(JustificationSection.Conclusion).FirstOrDefault();
                    if (conclusion != null)
                    {
                        SectionColored(col, "Conclusion", "#2563EB", body =>
                        {
                            body.Item().Background("#EFF6FF").Padding(10).Column(c =>
                            {
                                c.Item().Row(r =>
                                {
                                    r.ConstantItem(14).Text("i").FontColor("#2563EB");
                                    var reco = !string.IsNullOrWhiteSpace(conclusion.Value)
                                        ? $"Recommandation : {conclusion.Value}"
                                        : conclusion.Text;
                                    r.RelativeItem().Text(reco).FontSize(12).SemiBold().FontColor("#1D4ED8");
                                });
                                var text = conclusion.Detail ?? conclusion.Text;
                                if (!string.IsNullOrWhiteSpace(text) &&
                                    !string.Equals(text, conclusion.Value, StringComparison.Ordinal))
                                    c.Item().PaddingTop(3).Text(text).FontSize(10);
                            });
                        });
                    }

                    // Synthèse : paragraphe unique reprenant toutes les phrases (copie et lecture vocale)
                    Section(col, "Synthèse", body =>
                        body.Item().Text(string.Join(" · ", s.Justification.Select(j => j.Text)))
                            .FontSize(8.5f).FontColor(Colors.Grey.Darken1));
                }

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
    // Titre de section colore (sections structurees de la justification)
    private static void SectionColored(ColumnDescriptor col, string title, string color, Action<ColumnDescriptor> body)
    {
        col.Item().PaddingTop(14).Text(title).FontSize(12).SemiBold().FontColor(color);
        body(col);
    }

    private static string N0(double value) =>
        Math.Round(value, MidpointRounding.AwayFromZero).ToString("0", Fr);

    // Meme table semantique que l'ecran : excellent, bon, moyen, faible
    private static string ScoreColorHex(double score) => score switch
    {
        >= 80 => "#16A34A",
        >= 65 => "#2563EB",
        >= 50 => "#D97706",
        _ => "#DC2626"
    };

    private static string ArrowColorHex(string delta) => delta.TrimStart().StartsWith("↑") ? "#16A34A"
        : delta.TrimStart().StartsWith("↓") ? "#DC2626"
        : "#475569";

    private static string DeltaPillText(JustificationItem item)
    {
        var detail = item.Detail?.Trim() ?? "";
        const string prefix = "par rapport à ";
        if (detail.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            detail = detail[prefix.Length..];
        return string.IsNullOrWhiteSpace(detail) ? item.Delta ?? "" : $"{item.Delta} vs {detail}";
    }

    private static bool TryParseScore(string? text, out double value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        return double.TryParse(text, NumberStyles.Any, Fr, out value)
               || double.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out value);
    }
}
