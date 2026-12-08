using System.Globalization;
using System.Text;
using CsvHelper;
using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Application.Models;
using Vision.Application.Scoring;
using Vision.Application.Security;
using Vision.Domain.Entities;
using Vision.Domain.Enums;
using Vision.Infrastructure.Data;
using Vision.Infrastructure.Security;

namespace Vision.Infrastructure.Services;

// Import CSV de joueurs : apercu ligne par ligne (valide, invalide avec la
// raison, doublon ignore) puis import des lignes valides. Permission
// EditPlayer, audit de l'import.
public sealed class PlayerCsvImportService : IPlayerCsvImportService
{
    private static readonly CultureInfo Fr = Labels.Culture;

    private static readonly Dictionary<string, Position> PositionNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["gardien"] = Position.Goalkeeper,
        ["defenseurcentral"] = Position.CentreBack,
        ["lateral"] = Position.FullBack,
        ["milieudefensif"] = Position.DefensiveMid,
        ["milieucentral"] = Position.CentralMid,
        ["milieoffensif"] = Position.AttackingMid,
        ["ailier"] = Position.Winger,
        ["attaquant"] = Position.Striker
    };

    private readonly IDbContextFactory<VisionDbContext> _factory;
    private readonly ICurrentUserContext _user;
    private readonly IAuditLogService? _audit;

    public PlayerCsvImportService(IDbContextFactory<VisionDbContext> factory, ICurrentUserContext user,
        IAuditLogService? audit = null)
    {
        _factory = factory;
        _user = user;
        _audit = audit;
    }

    public string BuildTemplateCsv() =>
        "Prénom,Nom,Date de naissance,Nationalité,Taille (cm),Poids (kg),Pied,Poste,Club\n"
        + "Jean,Exemple,01/01/2006,Camerounaise,180,75,Droit,Milieu central,Académie Horizon\n";

    public async Task<PlayerImportPreview> PreviewAsync(string path,
        CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsurePermission(_user, Permission.EditPlayer);
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var parsed = await ParseAsync(db, path, cancellationToken);
        var previews = parsed.Rows.Select(r => r.ToPreview()).ToList();
        return new PlayerImportPreview(
            previews,
            previews.Count(r => r.IsValid && !r.IsDuplicate),
            previews.Count(r => !r.IsValid),
            previews.Count(r => r.IsValid && r.IsDuplicate));
    }

    public async Task<PlayerImportSummary> ImportAsync(string path,
        CancellationToken cancellationToken = default)
    {
        AccessGuard.EnsurePermission(_user, Permission.EditPlayer);
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var parsed = await ParseAsync(db, path, cancellationToken);

        var toImport = parsed.Rows
            .Where(r => r.IsValid && !r.IsDuplicate && r.Player != null)
            .Select(r => r.Player!)
            .ToList();
        db.Players.AddRange(toImport);
        await db.SaveChangesAsync(cancellationToken);

        if (_audit != null)
            await _audit.LogAsync(_user.UserId, "ImportPlayersCsv", "Player", toImport.Count.ToString());

        return new PlayerImportSummary(
            toImport.Count,
            parsed.Rows.Count(r => !r.IsValid),
            parsed.Rows.Count(r => r.IsValid && r.IsDuplicate));
    }

    private sealed record ParsedRow(
        int LineNumber,
        bool IsValid,
        bool IsDuplicate,
        string Reason,
        string DisplayName,
        Player? Player)
    {
        public PlayerImportRowPreview ToPreview() =>
            new(LineNumber, IsValid, IsDuplicate, Reason, DisplayName);
    }

    private sealed record ParsedFile(List<ParsedRow> Rows);

    private async Task<ParsedFile> ParseAsync(VisionDbContext db, string path,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(path))
            throw new InvalidOperationException("Fichier introuvable : " + path);

        var clubs = await db.Clubs.AsNoTracking()
            .Select(c => new { c.Id, c.Name })
            .ToListAsync(cancellationToken);
        var clubByName = clubs.ToDictionary(
            c => Normalize(c.Name), c => c.Id, StringComparer.OrdinalIgnoreCase);

        var existing = (await db.Players.AsNoTracking()
                .Select(p => new { p.FirstName, p.LastName, p.DateOfBirth })
                .ToListAsync(cancellationToken))
            .Select(p => DuplicateKey(p.FirstName, p.LastName, p.DateOfBirth))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var rows = new List<ParsedRow>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var reader = new StreamReader(path, Encoding.UTF8);
        using var csv = CsvReader.Create(reader, CsvReaderOptions.Default);
        var headers = csv.Headers ?? [];
        var columns = headers
            .Select((h, i) => (Name: Normalize(h), Index: i))
            .ToDictionary(x => x.Name, x => x.Index, StringComparer.OrdinalIgnoreCase);

        string Field(string normalizedName)
        {
            if (!columns.TryGetValue(normalizedName, out var index)) return "";
            return index < csv.FieldCount ? csv.GetString(index) ?? "" : "";
        }

        var line = 1;
        while (csv.Read())
        {
            cancellationToken.ThrowIfCancellationRequested();
            line++;
            var first = Field("prenom");
            var last = Field("nom");
            var display = $"{first} {last}".Trim();
            var row = new ParsedRow(line, false, false, "", display, null);

            Player? player = null;
            string? error = null;
            DateTime dob = default;
            int height = 0, weight = 0;
            Foot foot = Foot.Right;
            Position position = Position.CentralMid;

            if (string.IsNullOrWhiteSpace(first) || string.IsNullOrWhiteSpace(last))
                error = "Prénom ou nom manquant.";
            else if (!DateTime.TryParseExact(Field("datedenaissance").Trim(), "dd/MM/yyyy",
                         Fr, DateTimeStyles.None, out dob))
                error = "Date de naissance illisible (format jj/MM/aaaa attendu).";
            else if (AgeAt(dob) < 10 || AgeAt(dob) > 45)
                error = $"Âge invalide ({AgeAt(dob)} ans, 10 à 45 attendus).";
            else if (!int.TryParse(Field("taillecm"), out height) || height < 140 || height > 220)
                error = "Taille invalide (140 à 220 cm attendus).";
            else if (!int.TryParse(Field("poidskg"), out weight) || weight < 40 || weight > 130)
                error = "Poids invalide (40 à 130 kg attendus).";
            else if (ParseFoot(Field("pied")) is not { } parsedFoot)
                error = "Pied invalide (Droit, Gauche ou Les deux).";
            else if (ParsePosition(Field("poste")) is not { } parsedPosition)
                error = "Poste inconnu (utilisez un libellé du club, ex. Milieu offensif).";
            else
            {
                foot = parsedFoot;
                position = parsedPosition;
                var clubName = Field("club").Trim();
                var foundClubId = Guid.Empty;
                if (clubName.Length > 0
                    && !clubByName.TryGetValue(Normalize(clubName), out foundClubId))
                    error = $"Club introuvable : {clubName}.";
                else
                    player = new Player
                    {
                        FirstName = first.Trim(),
                        LastName = last.Trim(),
                        DateOfBirth = dob.Date,
                        Nationality = string.IsNullOrWhiteSpace(Field("nationalite"))
                            ? "Camerounaise" : Field("nationalite").Trim(),
                        HeightCm = height,
                        WeightKg = weight,
                        PreferredFoot = foot,
                        PrimaryPosition = position,
                        CurrentClubId = clubName.Length > 0 ? foundClubId : null,
                        Status = PlayerStatus.Tracked,
                        CreatedAt = DateTime.UtcNow
                    };
            }

            if (error != null)
            {
                rows.Add(row with { Reason = error });
                continue;
            }

            var key = DuplicateKey(first, last, dob);
            var duplicate = existing.Contains(key) || !seen.Add(key);
            rows.Add(row with
            {
                IsValid = true,
                IsDuplicate = duplicate,
                Reason = duplicate ? "Doublon (même nom et date de naissance) : ignoré." : "",
                Player = duplicate ? null : player
            });
            // Une ligne valide compte comme doublon potentiel pour les suivantes
            // (la cle a deja ete ajoutee a seen ci-dessus)
        }

        return new ParsedFile(rows);
    }

    private static int AgeAt(DateTime dob)
    {
        var today = DateTime.Today;
        var age = today.Year - dob.Year;
        if (dob.Date > today.AddYears(-age)) age--;
        return age;
    }

    private static string DuplicateKey(string first, string last, DateTime dob) =>
        $"{Normalize(last)}|{Normalize(first)}|{dob:yyyy-MM-dd}";

    private static Foot? ParseFoot(string value) => Normalize(value) switch
    {
        "droit" or "right" => Foot.Right,
        "gauche" or "left" => Foot.Left,
        "lesdeux" or "both" or "deux" => Foot.Both,
        _ => null
    };

    private static Position? ParsePosition(string value)
    {
        var normalized = Normalize(value);
        if (PositionNames.TryGetValue(normalized, out var byLabel)) return byLabel;
        return Enum.TryParse<Position>(value.Trim(), ignoreCase: true, out var byName)
            ? byName
            : null;
    }

    // Minuscules sans accents ni espaces : les en-tetes et valeurs deviennent comparables
    private static string Normalize(string value)
    {
        var decomposed = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder();
        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(ch)) builder.Append(char.ToLowerInvariant(ch));
        }
        return builder.ToString();
    }
}
