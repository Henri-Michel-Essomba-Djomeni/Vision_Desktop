using Microsoft.EntityFrameworkCore;
using Vision.Application.Abstractions;
using Vision.Application.Scoring;
using Vision.Domain.Entities;
using Vision.Domain.Enums;
using Vision.Infrastructure.Services;

namespace Vision.Infrastructure.Data;

// Donnees de demonstration deterministes (Random(42))
public static class SeedData
{
    // Marqueur global (ScoringSettings) : tant que la version est a jour,
    // le demarrage saute les controles d'idempotence des seeds.
    // A incrementer quand le contenu des seeds change.
    public const double CurrentSeedVersion = 20261201;
    private const string SeedVersionKey = "Seed.Version";

    public static async Task<double?> GetSeedVersionAsync(VisionDbContext db) =>
        await db.ScoringSettings.AsNoTracking()
            .Where(s => s.Key == SeedVersionKey)
            .Select(s => (double?)s.Value)
            .FirstOrDefaultAsync();

    public static async Task SetSeedVersionAsync(VisionDbContext db, double version)
    {
        var row = await db.ScoringSettings.FirstOrDefaultAsync(s => s.Key == SeedVersionKey);
        if (row == null)
            db.ScoringSettings.Add(new ScoringSetting { Key = SeedVersionKey, Value = version });
        else
            row.Value = version;
        await db.SaveChangesAsync();
    }
    private sealed record Plan(int Base, int Age, int Progression, int EvalCount, int MatchCount, int Noise);

    private static readonly string[] FirstNames =
    {
        "Brice", "Junior", "Arnaud", "Cédric", "Yannick", "Ulrich", "Franck", "Serge", "Hervé", "Landry",
        "Rodrigue", "Boris", "Kevin", "Steve", "Wilfried", "Christian", "Gaël", "Axel", "Désiré", "Joël"
    };

    private static readonly string[] LastNames =
    {
        "Mbarga", "Fotso", "Tchinda", "Nguemo", "Atangana", "Biyik", "Owona", "Manga", "Kouam", "Tagne",
        "Ndongo", "Bekolo", "Mvondo", "Essama", "Yimga", "Kenfack", "Djoumessi", "Ouandji", "Tchamba", "Nkomo"
    };

    private static readonly string[] Opponents =
    {
        "Académie Horizon", "FC Mfoundi", "Union Littoral", "Racing Bafoussam", "Astres de Garoua",
        "AS Kribi Océan", "Panthères de Ngaoundéré", "Lions de Bamenda"
    };

    // Statistiques par 90 minutes, indexees par (int)Position :
    // Gardien, Central, Lateral, Mil. def., Mil. central, Mil. off., Ailier, Attaquant
    private static readonly double[] GoalsP90 = { 0, .05, .06, .06, .15, .35, .45, .80 };
    private static readonly double[] AssistsP90 = { 0, .03, .15, .08, .20, .35, .30, .20 };
    private static readonly double[] KeyPassP90 = { 0, .2, 1.0, .6, 1.2, 2.0, 1.5, .8 };
    private static readonly double[] ExtraShotsP90 = { 0, .5, .5, .5, 1.0, 1.5, 1.8, 2.5 };
    private static readonly double[] PassesP90 = { 30, 55, 45, 60, 65, 50, 35, 25 };
    private static readonly double[] DribblesP90 = { 0, 1, 3, 1.5, 3, 4, 6, 3 };
    private static readonly double[] TacklesP90 = { 0, 2.5, 2.2, 3, 2, .8, .8, .3 };
    private static readonly double[] InterceptP90 = { 0, 2.5, 1.5, 2.5, 1.3, .5, .4, .2 };

    public static async Task EnsureSeedAsync(VisionDbContext db)
    {
        if (await db.Users.AnyAsync()) return;

        var rng = new Random(42);
        var now = DateTime.Today;
        var config = DefaultScoringConfig.Create();

        // ---- Comptes ----
        var admin = new User { Username = "admin", DisplayName = "Administrateur Vision", Role = UserRole.Admin,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Vision2026!", 6) };
        var scout = new User { Username = "scout", DisplayName = "Scout Vision", Role = UserRole.Scout,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Scout2026!", 6) };
        db.Users.AddRange(admin, scout);

        // ---- Clubs ----
        var clubs = new List<Club>
        {
            new() { Name = "Académie Horizon", Country = "Cameroun", City = "Yaoundé", Level = ClubLevel.Academy },
            new() { Name = "FC Mfoundi", Country = "Cameroun", City = "Yaoundé", Level = ClubLevel.Amateur },
            new() { Name = "Union Littoral", Country = "Cameroun", City = "Douala", Level = ClubLevel.Professional },
            new() { Name = "Racing Bafoussam", Country = "Cameroun", City = "Bafoussam", Level = ClubLevel.Professional },
            new() { Name = "Astres de Garoua", Country = "Cameroun", City = "Garoua", Level = ClubLevel.Professional },
            new() { Name = "AS Kribi Océan", Country = "Cameroun", City = "Kribi", Level = ClubLevel.Amateur },
        };
        db.Clubs.AddRange(clubs);

        // ---- Joueurs, evaluations, matchs, carriere ----
        var players = new List<Player>();
        var plans = new List<Plan>();
        for (int i = 0; i < 40; i++)
        {
            var plan = PlanFor(i, rng);
            var pos = (Position)(i % 8);
            var club = clubs[i % 6];

            var height = Math.Clamp(BaseHeight(pos) + rng.Next(-6, 7), 140, 220);
            var player = new Player
            {
                FirstName = FirstNames[i % 20],
                LastName = LastNames[(i * 7 + (i / 20) * 5 + 3) % 20],
                DateOfBirth = now.AddYears(-plan.Age).AddDays(-rng.Next(1, 300)),
                Nationality = PickNationality(rng),
                HeightCm = height,
                WeightKg = Math.Clamp(height - 100 + rng.Next(-5, 6), 40, 130),
                PreferredFoot = PickFoot(rng),
                PrimaryPosition = pos,
                CurrentClubId = club.Id,
                Status = i % 5 == 0 ? PlayerStatus.InSquad : PlayerStatus.Tracked,
                CreatedAt = DateTime.UtcNow.AddDays(-rng.Next(30, 400))
            };
            players.Add(player);
            plans.Add(plan);
            db.Players.Add(player);

            AddEvaluations(db, player, plan, config, scout, admin, now, rng);
            AddMatches(db, player, plan, now, rng);
            AddCareer(db, player, plan, clubs, i, now, rng);
        }

        // ---- Blessures : 10 dont 2 actives (le joueur 1 cumule les recidives : risque eleve) ----
        void Injure(int idx, string type, string part, InjurySeverity sev, int startAgo, int endOffset, bool active) =>
            db.Injuries.Add(new Injury
            {
                PlayerId = players[idx].Id, Type = type, BodyPart = part, Severity = sev,
                StartDate = now.AddDays(-startAgo), ExpectedReturn = now.AddDays(endOffset),
                ActualReturn = active ? null : now.AddDays(endOffset)
            });
        Injure(1, "Élongation", "Cuisse", InjurySeverity.Moderate, 330, -300, false);
        Injure(1, "Élongation", "Cuisse", InjurySeverity.Moderate, 220, -190, false);
        Injure(1, "Entorse", "Genou", InjurySeverity.Moderate, 130, -100, false);
        Injure(1, "Récidive musculaire", "Cuisse", InjurySeverity.Moderate, 20, 25, true);
        Injure(18, "Entorse", "Cheville", InjurySeverity.Minor, 10, 20, true);
        Injure(8, "Contusion", "Épaule", InjurySeverity.Minor, 200, -170, false);
        Injure(12, "Entorse", "Cheville", InjurySeverity.Minor, 90, -75, false);
        Injure(21, "Rupture ligamentaire", "Genou", InjurySeverity.Severe, 400, -340, false);
        Injure(26, "Déchirure", "Mollet", InjurySeverity.Moderate, 60, -45, false);
        Injure(30, "Lombalgie", "Dos", InjurySeverity.Minor, 150, -140, false);

        // ---- Contrats : 6 dont 3 expirant dans moins de 6 mois ----
        int[] contractPlayers = { 0, 2, 4, 7, 9, 11 };
        int[] contractEnds = { 60, 120, 150, 400, 700, 900 };
        for (int k = 0; k < contractPlayers.Length; k++)
        {
            var p = players[contractPlayers[k]];
            db.Contracts.Add(new Contract
            {
                PlayerId = p.Id, ClubId = p.CurrentClubId!.Value,
                StartDate = now.AddYears(-2), EndDate = now.AddDays(contractEnds[k]),
                AnnualSalary = rng.Next(3, 40) * 1_000_000m, ReleaseClause = rng.Next(20, 200) * 1_000_000m
            });
        }

        // ---- Objectifs de carriere : 12 ----
        var goals = new (string Title, GoalCategory Cat)[]
        {
            ("Signer son premier contrat professionnel", GoalCategory.Contract), ("Atteindre 10 buts cette saison", GoalCategory.Sporting),
            ("Gagner 5 points d'endurance", GoalCategory.Physical), ("Obtenir un diplôme sportif", GoalCategory.Education),
            ("Renouveler son contrat", GoalCategory.Contract), ("Rejoindre un club d'élite", GoalCategory.Sporting),
            ("Devenir titulaire indiscutable", GoalCategory.Sporting), ("Réduire les blessures musculaires", GoalCategory.Physical),
            ("Passer son baccalauréat", GoalCategory.Education), ("Améliorer le pied faible", GoalCategory.Sporting),
            ("Intégrer la sélection nationale", GoalCategory.Sporting), ("Prendre 3 kg de masse musculaire", GoalCategory.Physical)
        };
        for (int g = 0; g < goals.Length; g++)
            db.CareerGoals.Add(new CareerGoal
            {
                PlayerId = players[g].Id, Title = goals[g].Title, Category = goals[g].Cat,
                TargetDate = now.AddMonths(rng.Next(2, 12)),
                Progress = g == 3 ? 100 : rng.Next(10, 91),
                Status = g == 3 ? GoalStatus.Achieved : GoalStatus.InProgress
            });

        // ---- Shortlists : 2 ----
        var s1 = new Shortlist { Name = "Pépites à suivre", OwnerId = scout.Id };
        var s2 = new Shortlist { Name = "Défenseurs ciblés", OwnerId = admin.Id };
        foreach (var (idx, reason) in new[] { (6, "Ailier de 18 ans en forte progression"), (14, "Vitesse et dribble hors norme"), (13, "Vision de jeu précoce") })
        { s1.Items.Add(new ShortlistItem { PlayerId = players[idx].Id, Reason = reason }); players[idx].Status = PlayerStatus.Shortlisted; }
        foreach (var (idx, reason) in new[] { (1, "Leader défensif, surveiller le médical"), (9, "Jeune central prometteur") })
        { s2.Items.Add(new ShortlistItem { PlayerId = players[idx].Id, Reason = reason }); players[idx].Status = PlayerStatus.Shortlisted; }
        db.Shortlists.AddRange(s1, s2);

        // ---- Parametres de scoring ----
        foreach (var (pos, weights) in config.Weights)
            foreach (var (attr, weight) in weights)
                db.ScoringWeights.Add(new ScoringWeight { Position = pos, Attribute = attr, Weight = weight });
        foreach (var (key, value) in config.ToSettings())
            db.ScoringSettings.Add(new ScoringSetting { Key = key, Value = value });

        await db.SaveChangesAsync();
    }

    // Plan de chaque joueur : les profils de demonstration sont garantis par construction
    private static Plan PlanFor(int i, Random rng) => i switch
    {
        // 4 joueurs confirmes de tres haut niveau (le 1 est le joueur a risque de blessure)
        7 => new Plan(90, 27, 0, 3, 13, 4),
        5 => new Plan(90, 25, 0, 3, 12, 4),
        4 => new Plan(90, 29, 0, 3, 12, 4),
        1 => new Plan(90, 31, 0, 3, 12, 4),
        // Pepites : le 6 est l'ailier de 18 ans en forte progression
        6 => new Plan(80, 18, 4, 3, 11, 4),
        14 => new Plan(80, 17, 4, 3, 10, 4),
        13 => new Plan(80, 18, 4, 3, 10, 4),
        11 => new Plan(80, 19, 4, 3, 10, 4),
        // Pepite a donnees insuffisantes (1 evaluation, 1 match)
        15 => new Plan(80, 17, 4, 1, 1, 4),
        // Jeunes a suivre
        2 or 10 or 12 or 20 or 3 or 9 => new Plan(67, 18, 4, 3, 10, 4),
        17 or 22 => new Plan(70, 19, 4, 3, 10, 4),
        // Ages extremes
        16 => new Plan(Tier(rng), 16, 3, 2, 9, 8),
        24 => new Plan(Tier(rng), 33, 0, 2, 9, 8),
        // Les autres : aleatoire
        _ => RandomPlan(rng)
    };

    private static Plan RandomPlan(Random rng)
    {
        int age = rng.Next(20, 33);
        return new Plan(Tier(rng), age, age < 23 ? rng.Next(0, 5) : 0, rng.Next(2, 4), rng.Next(8, 16), 8);
    }

    // Paliers : Elite 78, Bon 68, Moyen 58, Faible 46
    private static int Tier(Random rng)
    {
        double d = rng.NextDouble();
        return d < 0.10 ? 78 : d < 0.40 ? 68 : d < 0.80 ? 58 : 46;
    }

    private static void AddEvaluations(VisionDbContext db, Player player, Plan plan, ScoringConfig config,
        User scout, User admin, DateTime now, Random rng)
    {
        // Attributs a fort poids (>= 3) : base +/- bruit ; les autres : base - 15 +/- bruit
        var strong = config.Weights[player.PrimaryPosition].Where(kv => kv.Value >= 3).Select(kv => kv.Key).ToHashSet();
        var baseValues = new Dictionary<AttributeKey, double>();
        foreach (var attr in Enum.GetValues<AttributeKey>())
        {
            double center = strong.Contains(attr) ? plan.Base : plan.Base - 15;
            baseValues[attr] = center + (rng.NextDouble() * 2 - 1) * plan.Noise;
        }

        var contexts = new[] { EvaluationContext.Match, EvaluationContext.Training, EvaluationContext.Video };
        var latest = now.AddDays(-rng.Next(10, 30));
        for (int k = 0; k < plan.EvalCount; k++)
        {
            int stepsBack = plan.EvalCount - 1 - k;
            var eval = new Evaluation
            {
                PlayerId = player.Id, EvaluatorId = k % 2 == 0 ? scout.Id : admin.Id,
                Date = latest.AddDays(-120 * stepsBack), Context = contexts[k % 3],
                Comment = k == plan.EvalCount - 1 ? "Évaluation la plus récente." : null
            };
            foreach (var attr in Enum.GetValues<AttributeKey>())
            {
                double v = baseValues[attr] - plan.Progression * stepsBack + (rng.NextDouble() * 2 - 1);
                eval.Scores.Add(new EvaluationScore { Attribute = attr, Value = (int)Math.Clamp(Math.Round(v), 20, 95) });
            }
            db.Evaluations.Add(eval);
        }
    }

    private static void AddMatches(VisionDbContext db, Player player, Plan plan, DateTime now, Random rng)
    {
        int pos = (int)player.PrimaryPosition;
        bool keeper = player.PrimaryPosition == Position.Goalkeeper;
        double q = Math.Clamp((plan.Base - 40) / 50.0, 0, 1); // qualite de 0 a 1
        double perf = 0.4 + 1.2 * q;

        for (int j = 0; j < plan.MatchCount; j++)
        {
            int minutes = plan.MatchCount == 1 ? 90 : rng.Next(55, 91);
            double f = minutes / 90.0;

            int goals = Poisson(rng, GoalsP90[pos] * perf * f);
            int assists = Poisson(rng, AssistsP90[pos] * perf * f);
            int extraShots = Poisson(rng, ExtraShotsP90[pos] * f);
            int shots = goals + extraShots;
            int onTarget = goals + (extraShots > 0 ? rng.Next(0, extraShots + 1) : 0);

            int attempted = (int)Math.Round(PassesP90[pos] * f * (0.8 + 0.4 * rng.NextDouble()));
            double accuracy = Math.Clamp(0.65 + 0.28 * q + (rng.NextDouble() * 0.1 - 0.05), 0.5, 0.95);
            int dribAttempted = (int)Math.Round(DribblesP90[pos] * f * (0.7 + 0.6 * rng.NextDouble()));
            double rating = 5.6 + 1.8 * q + (rng.NextDouble() * 0.8 - 0.4) + (goals > 0 ? 0.4 : 0) + (assists > 0 ? 0.2 : 0);

            db.MatchStats.Add(new MatchStat
            {
                PlayerId = player.Id,
                Date = now.AddDays(-(j * 7 + rng.Next(0, 3) + 2)),
                Opponent = Opponents[rng.Next(Opponents.Length)],
                Competition = j % 4 == 3 ? "Coupe" : "Championnat",
                MinutesPlayed = minutes, Goals = goals, Assists = assists, Shots = shots, ShotsOnTarget = onTarget,
                KeyPasses = Poisson(rng, KeyPassP90[pos] * perf * f),
                PassesAttempted = attempted, PassesCompleted = (int)Math.Round(attempted * accuracy),
                DribblesAttempted = dribAttempted, DribblesWon = (int)Math.Round(dribAttempted * (0.4 + 0.3 * q)),
                TacklesWon = Poisson(rng, TacklesP90[pos] * (0.6 + 0.8 * q) * f),
                Interceptions = Poisson(rng, InterceptP90[pos] * (0.6 + 0.8 * q) * f),
                Saves = keeper ? Poisson(rng, 3.5 * f) : 0,
                GoalsConceded = keeper ? Poisson(rng, (1.6 - 1.0 * q) * f) : 0,
                YellowCards = rng.NextDouble() < 0.10 ? 1 : 0,
                RedCards = rng.NextDouble() < 0.01 ? 1 : 0,
                Rating = Math.Round(Math.Clamp(rating, 4.5, 9.5), 1)
            });
        }
    }

    private static void AddCareer(VisionDbContext db, Player player, Plan plan, List<Club> clubs, int idx, DateTime now, Random rng)
    {
        var start = now.AddMonths(-rng.Next(6, 36));
        db.CareerEntries.Add(new CareerEntry
        {
            PlayerId = player.Id, ClubId = player.CurrentClubId!.Value, StartDate = start,
            Type = plan.Age < 19 ? CareerEntryType.Youth : CareerEntryType.Permanent,
            Appearances = rng.Next(5, 60),
            Goals = player.PrimaryPosition == Position.Goalkeeper ? 0 : rng.Next(0, player.PrimaryPosition == Position.Striker ? 25 : 8)
        });
        if (plan.Age >= 20)
            db.CareerEntries.Add(new CareerEntry
            {
                PlayerId = player.Id, ClubId = clubs[(idx + 1) % clubs.Count].Id,
                StartDate = start.AddMonths(-rng.Next(12, 36)), EndDate = start,
                Type = idx % 3 == 0 ? CareerEntryType.Loan : CareerEntryType.Permanent,
                Appearances = rng.Next(10, 80), Goals = rng.Next(0, 12),
                TransferFee = idx % 3 == 0 ? null : rng.Next(1, 30) * 1_000_000m
            });
    }

    private static int BaseHeight(Position p) => p switch
    {
        Position.Goalkeeper => 186, Position.CentreBack => 184, Position.FullBack => 176, Position.DefensiveMid => 181,
        Position.CentralMid => 178, Position.AttackingMid => 175, Position.Winger => 173, _ => 181
    };

    private static string PickNationality(Random rng)
    {
        double d = rng.NextDouble();
        return d < 0.75 ? "Camerounaise" : d < 0.85 ? "Gabonaise" : d < 0.92 ? "Ivoirienne" : "Congolaise";
    }

    private static Foot PickFoot(Random rng)
    {
        double d = rng.NextDouble();
        return d < 0.70 ? Foot.Right : d < 0.95 ? Foot.Left : Foot.Both;
    }

    // Loi de Poisson (algorithme de Knuth)
    private static int Poisson(Random rng, double lambda)
    {
        if (lambda <= 0) return 0;
        double limit = Math.Exp(-lambda), p = 1;
        int k = 0;
        do { k++; p *= rng.NextDouble(); } while (p > limit);
        return k - 1;
    }

    // Effectif elargi fictif (idempotent) : environ 140 joueurs non archives,
    // deterministe (Random(7)), memes generateurs que le seed d'origine.
    public static async Task EnsureLargeSquadAsync(VisionDbContext db)
    {
        var existing = await db.Players.AsNoTracking()
            .CountAsync(p => p.Status != PlayerStatus.Archived);
        if (existing >= 140) return;

        var clubs = await db.Clubs.AsNoTracking().OrderBy(c => c.Id).ToListAsync();
        if (clubs.Count == 0) return;
        var scout = await db.Users.FirstOrDefaultAsync(u => u.Username == "scout")
                    ?? await db.Users.FirstOrDefaultAsync(u => u.Role == UserRole.Scout);
        var admin = await db.Users.FirstOrDefaultAsync(u => u.Username == "admin");
        if (scout == null || admin == null) return;

        var rng = new Random(7);
        var now = DateTime.Today;
        var config = DefaultScoringConfig.Create();
        var usedNames = (await db.Players.AsNoTracking()
            .Select(p => p.FirstName + " " + p.LastName).ToListAsync())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var toAdd = 140 - existing;
        for (int i = 0; i < toAdd; i++)
        {
            var pos = (Position)(i % 8);
            int age = rng.NextDouble() < 0.45 ? rng.Next(16, 22) : rng.Next(22, 35);
            var plan = new Plan(Tier(rng), age, age < 23 ? rng.Next(0, 5) : 0,
                rng.Next(2, 4), rng.Next(8, 16), 8);

            string first = "", last = "";
            var fullName = "";
            for (var attempt = 0; attempt < 60; attempt++)
            {
                first = FirstNames[rng.Next(FirstNames.Length)];
                last = LastNames[rng.Next(LastNames.Length)];
                fullName = first + " " + last;
                if (!usedNames.Contains(fullName)) break;
            }
            usedNames.Add(fullName);

            var height = Math.Clamp(BaseHeight(pos) + rng.Next(-6, 7), 140, 220);
            var player = new Player
            {
                FirstName = first,
                LastName = last,
                DateOfBirth = now.AddYears(-age).AddDays(-rng.Next(1, 300)),
                Nationality = PickNationality(rng),
                HeightCm = height,
                WeightKg = Math.Clamp(height - 100 + rng.Next(-5, 6), 40, 130),
                PreferredFoot = PickFoot(rng),
                PrimaryPosition = pos,
                CurrentClubId = clubs[i % clubs.Count].Id,
                Status = i % 5 == 0 ? PlayerStatus.InSquad : PlayerStatus.Tracked,
                CreatedAt = DateTime.UtcNow.AddDays(-rng.Next(30, 400))
            };
            db.Players.Add(player);

            AddEvaluations(db, player, plan, config, scout, admin, now, rng);
            AddMatches(db, player, plan, now, rng);
            AddCareer(db, player, plan, clubs, i + 100, now, rng);

            if (i % 9 == 0)
            {
                var end = now.AddDays(-rng.Next(20, 120));
                db.Injuries.Add(new Injury
                {
                    PlayerId = player.Id, Type = "Entorse", BodyPart = "Cheville",
                    Severity = InjurySeverity.Minor,
                    StartDate = end.AddDays(-30), ExpectedReturn = end, ActualReturn = end
                });
            }
            else if (i % 23 == 0)
            {
                db.Injuries.Add(new Injury
                {
                    PlayerId = player.Id, Type = "Élongation", BodyPart = "Cuisse",
                    Severity = InjurySeverity.Moderate,
                    StartDate = now.AddDays(-rng.Next(3, 20)),
                    ExpectedReturn = now.AddDays(rng.Next(10, 40)), ActualReturn = null
                });
            }

            if (i % 8 == 0)
            {
                db.Contracts.Add(new Contract
                {
                    PlayerId = player.Id, ClubId = player.CurrentClubId!.Value,
                    StartDate = now.AddYears(-1), EndDate = now.AddDays(rng.Next(60, 900)),
                    AnnualSalary = rng.Next(1, 25) * 1_000_000m,
                    ReleaseClause = rng.Next(10, 120) * 1_000_000m
                });
            }
        }

        await db.SaveChangesAsync();
    }

    // Historique hebdomadaire sur 12 mois pour les joueurs sans historique complet (idempotent)
    public static async Task EnsureSnapshotHistoryAsync(VisionDbContext db, IScoringEngine engine,
        ScoringConfig config)
    {
        // AsSplitQuery : sans lui, EF multiplie les collections (produit cartesien tres lent)
        var players = await db.Players.AsNoTracking()
            .Include(p => p.Evaluations).ThenInclude(e => e.Scores)
            .Include(p => p.MatchStats)
            .Include(p => p.Injuries)
            .AsSplitQuery()
            .ToListAsync();
        var today = DateTime.Today;

        // Toutes les dates existantes en une requete : les joueurs complets sont sautes
        var existing = (await db.PlayerSnapshots.AsNoTracking()
                .Select(s => new { s.PlayerId, s.Date })
                .ToListAsync())
            .GroupBy(s => s.PlayerId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Date.Date).ToHashSet());

        var work = new List<(Player Player, DateTime Date)>();
        foreach (var player in players)
        {
            var dates = existing.GetValueOrDefault(player.Id) ?? [];
            if (dates.Count >= 53) continue;
            for (var d = today.AddDays(-52 * 7); d <= today; d = d.AddDays(7))
            {
                var date = d.Date;
                if (dates.Contains(date)) continue;
                work.Add((player, date));
            }
        }

        // Moteur pur et sans etat : les calculs sont parallelises, l'ecriture reste sequentielle
        var computed = new System.Collections.Concurrent.ConcurrentBag<PlayerSnapshot>();
        await Parallel.ForEachAsync(work,
            new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount },
            (item, _) =>
            {
                var input = ScoringInputBuilder.Build(item.Player, item.Date);
                var score = engine.Compute(input, config);
                computed.Add(new PlayerSnapshot
                {
                    PlayerId = item.Player.Id,
                    Date = item.Date,
                    CurrentAbility = score.CurrentAbility,
                    Potential = score.Potential,
                    Performance = score.Performance,
                    TalentScore = score.TalentScore,
                    Confidence = score.Confidence,
                    InjuryRisk = score.InjuryRisk
                });
                return ValueTask.CompletedTask;
            });

        // Une seule sauvegarde EF : une transaction pour les 7420 lignes
        db.PlayerSnapshots.AddRange(computed);
        await db.SaveChangesAsync();
    }

    // Comptes de demonstration (idempotent, verifie chaque Username).
    // Les mots de passe ne sont haches que pour les comptes manquants, en parallele :
    // BCrypt coute cher et le demarrage complet doit rester rapide (facteur 6 :
    // comptes de demonstration publics uniquement, jamais les vrais comptes).
    public static async Task EnsureRolesAsync(VisionDbContext db)
    {
        var players = await db.Players.AsNoTracking()
            .OrderBy(p => p.LastName).ThenBy(p => p.FirstName)
            .Take(3).ToListAsync();

        var specs = new List<(string Username, string DisplayName, UserRole Role, string Password, Guid? PlayerId)>
        {
            ("admin", "Administrateur Vision", UserRole.Admin, "Vision2026!", null),
            ("president", "Président", UserRole.President, "President2026!", null),
            ("vp", "Vice-président", UserRole.VicePresident, "Vice2026!", null),
            ("coach", "Entraîneur principal", UserRole.HeadCoach, "Coach2026!", null),
            ("coach.gardiens", "Entraîneur des gardiens", UserRole.GoalkeeperCoach, "Gardiens2026!", null),
            ("coach.defense", "Entraîneur des défenseurs", UserRole.DefenderCoach, "Defense2026!", null),
            ("coach.milieu", "Entraîneur du milieu", UserRole.MidfieldCoach, "Milieu2026!", null),
            ("coach.attaque", "Entraîneur des attaquants", UserRole.AttackerCoach, "Attaque2026!", null),
            ("prepa", "Préparateur physique", UserRole.FitnessCoach, "Prepa2026!", null),
            ("medecin", "Médecin", UserRole.Doctor, "Medecin2026!", null),
            ("scout", "Scout Vision", UserRole.Scout, "Scout2026!", null),
            ("analyste", "Analyste", UserRole.Analyst, "Analyste2026!", null)
        };

        for (int i = 0; i < players.Count; i++)
        {
            var p = players[i];
            specs.Add(($"joueur.{Slug(p.FirstName)}.{Slug(p.LastName)}.{i + 1}",
                $"{p.FirstName} {p.LastName}", UserRole.Player, "Joueur2026!", p.Id));
        }

        var existing = await db.Users.Select(u => u.Username.ToLower()).ToListAsync();
        var existingSet = existing.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missing = specs.Where(s => !existingSet.Contains(s.Username)).ToList();
        if (missing.Count == 0) return;

        var users = await Task.WhenAll(missing.Select(async spec => await Task.Run(() => new User
        {
            Username = spec.Username,
            DisplayName = spec.DisplayName,
            Role = spec.Role,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(spec.Password, 6),
            PlayerId = spec.PlayerId,
            IsActive = true,
            MustChangePassword = spec.PlayerId.HasValue || spec.Username != "admin" && spec.Username != "scout"
        })));

        db.Users.AddRange(users);
        await db.SaveChangesAsync();
    }

    private static string Slug(string value)
    {
        var normalized = value.Normalize(System.Text.NormalizationForm.FormD);
        var chars = normalized.Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c)
            != System.Globalization.UnicodeCategory.NonSpacingMark);
        return new string(chars.ToArray()).ToLowerInvariant().Replace(" ", "");
    }
}
