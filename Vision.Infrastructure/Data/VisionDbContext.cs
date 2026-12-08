using Microsoft.EntityFrameworkCore;
using Vision.Domain.Entities;
using Vision.Domain.Enums;

namespace Vision.Infrastructure.Data;

public class VisionDbContext : DbContext
{
    public VisionDbContext(DbContextOptions<VisionDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Club> Clubs => Set<Club>();
    public DbSet<Player> Players => Set<Player>();
    public DbSet<Evaluation> Evaluations => Set<Evaluation>();
    public DbSet<EvaluationScore> EvaluationScores => Set<EvaluationScore>();
    public DbSet<MatchStat> MatchStats => Set<MatchStat>();
    public DbSet<CareerEntry> CareerEntries => Set<CareerEntry>();
    public DbSet<Contract> Contracts => Set<Contract>();
    public DbSet<Injury> Injuries => Set<Injury>();
    public DbSet<CareerGoal> CareerGoals => Set<CareerGoal>();
    public DbSet<PlayerNote> PlayerNotes => Set<PlayerNote>();
    public DbSet<Shortlist> Shortlists => Set<Shortlist>();
    public DbSet<ShortlistItem> ShortlistItems => Set<ShortlistItem>();
    public DbSet<ScoringWeight> ScoringWeights => Set<ScoringWeight>();
    public DbSet<ScoringSetting> ScoringSettings => Set<ScoringSetting>();
    public DbSet<TalentReport> TalentReports => Set<TalentReport>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<NotificationDelivery> NotificationDeliveries => Set<NotificationDelivery>();
    public DbSet<AppSetting> AppSettings => Set<AppSetting>();
    public DbSet<VideoClip> VideoClips => Set<VideoClip>();
    public DbSet<VideoMarker> VideoMarkers => Set<VideoMarker>();
    public DbSet<VideoAnalysis> VideoAnalyses => Set<VideoAnalysis>();
    public DbSet<AssistantSession> AssistantSessions => Set<AssistantSession>();
    public DbSet<SocialPost> SocialPosts => Set<SocialPost>();
    public DbSet<PlayerSnapshot> PlayerSnapshots => Set<PlayerSnapshot>();
    public DbSet<Poll> Polls => Set<Poll>();
    public DbSet<PollOption> PollOptions => Set<PollOption>();
    public DbSet<PollVote> PollVotes => Set<PollVote>();
    public DbSet<Lineup> Lineups => Set<Lineup>();
    public DbSet<LineupSlot> LineupSlots => Set<LineupSlot>();
    public DbSet<Strategy> Strategies => Set<Strategy>();
    public DbSet<TrainingSession> TrainingSessions => Set<TrainingSession>();

    // Toutes les enumerations sont stockees en texte
    protected override void ConfigureConventions(ModelConfigurationBuilder b)
    {
        b.Properties<Position>().HaveConversion<string>();
        b.Properties<Foot>().HaveConversion<string>();
        b.Properties<PlayerStatus>().HaveConversion<string>();
        b.Properties<AttributeKey>().HaveConversion<string>();
        b.Properties<EvaluationContext>().HaveConversion<string>();
        b.Properties<ClubLevel>().HaveConversion<string>();
        b.Properties<CareerEntryType>().HaveConversion<string>();
        b.Properties<InjurySeverity>().HaveConversion<string>();
        b.Properties<GoalCategory>().HaveConversion<string>();
        b.Properties<GoalStatus>().HaveConversion<string>();
        b.Properties<UserRole>().HaveConversion<string>();
        b.Properties<Recommendation>().HaveConversion<string>();
        b.Properties<PlayerProfile>().HaveConversion<string>();
        b.Properties<NotificationType>().HaveConversion<string>();
        b.Properties<NotificationChannel>().HaveConversion<string>();
        b.Properties<NotificationPriority>().HaveConversion<string>();
        b.Properties<NotificationTargetKind>().HaveConversion<string>();
        b.Properties<NotificationDeliveryStatus>().HaveConversion<string>();
        b.Properties<VideoSource>().HaveConversion<string>();
        b.Properties<VideoMarkerType>().HaveConversion<string>();
        b.Properties<VideoAnalysisStatus>().HaveConversion<string>();
        b.Properties<SocialPlatform>().HaveConversion<string>();
        b.Properties<SocialPostStatus>().HaveConversion<string>();
        b.Properties<FormationCode>().HaveConversion<string>();
        b.Properties<LineupStatus>().HaveConversion<string>();
        b.Properties<StrategyVisibility>().HaveConversion<string>();
        b.Properties<TrainingType>().HaveConversion<string>();
    }

    protected override void OnModelCreating(ModelBuilder m)
    {
        m.Entity<User>().HasIndex(u => u.Username).IsUnique();
        m.Entity<EvaluationScore>().HasIndex(s => new { s.EvaluationId, s.Attribute }).IsUnique();
        m.Entity<ScoringWeight>().HasIndex(w => new { w.Position, w.Attribute }).IsUnique();
        m.Entity<ScoringSetting>().HasIndex(s => s.Key).IsUnique();
        m.Entity<Player>().HasIndex(p => p.LastName);

        // Club supprime : le joueur reste, sans club
        m.Entity<Player>().HasOne(p => p.CurrentClub).WithMany()
            .HasForeignKey(p => p.CurrentClubId).OnDelete(DeleteBehavior.SetNull);

        // Donnees dependantes d'un joueur : suppression en cascade
        m.Entity<Evaluation>().HasOne(e => e.Player).WithMany(p => p.Evaluations)
            .HasForeignKey(e => e.PlayerId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<MatchStat>().HasOne(x => x.Player).WithMany(p => p.MatchStats)
            .HasForeignKey(x => x.PlayerId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<CareerEntry>().HasOne(x => x.Player).WithMany(p => p.CareerEntries)
            .HasForeignKey(x => x.PlayerId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<Contract>().HasOne(x => x.Player).WithMany(p => p.Contracts)
            .HasForeignKey(x => x.PlayerId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<Injury>().HasOne(x => x.Player).WithMany(p => p.Injuries)
            .HasForeignKey(x => x.PlayerId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<CareerGoal>().HasOne(x => x.Player).WithMany(p => p.Goals)
            .HasForeignKey(x => x.PlayerId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<PlayerNote>().HasOne(x => x.Player).WithMany(p => p.Notes)
            .HasForeignKey(x => x.PlayerId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<TalentReport>().HasOne(x => x.Player).WithMany(p => p.Reports)
            .HasForeignKey(x => x.PlayerId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<ShortlistItem>().HasOne(x => x.Player).WithMany()
            .HasForeignKey(x => x.PlayerId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<ShortlistItem>().HasOne(x => x.Shortlist).WithMany(s => s.Items)
            .HasForeignKey(x => x.ShortlistId).OnDelete(DeleteBehavior.Cascade);

        // Les clubs et utilisateurs ne sont jamais supprimes en cascade
        m.Entity<CareerEntry>().HasOne(x => x.Club).WithMany()
            .HasForeignKey(x => x.ClubId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<Contract>().HasOne(x => x.Club).WithMany()
            .HasForeignKey(x => x.ClubId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<Evaluation>().HasOne(x => x.Evaluator).WithMany()
            .HasForeignKey(x => x.EvaluatorId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<PlayerNote>().HasOne(x => x.Author).WithMany()
            .HasForeignKey(x => x.AuthorId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<Shortlist>().HasOne(x => x.Owner).WithMany()
            .HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Restrict);

        // Comptes joueurs lies a un profil Player
        m.Entity<User>().HasOne(u => u.Player).WithMany()
            .HasForeignKey(u => u.PlayerId).OnDelete(DeleteBehavior.SetNull);
        m.Entity<AuditLog>().HasIndex(a => a.At);

        // Notifications : une DedupKey n'apparait qu'une fois par destinataire
        m.Entity<Notification>().HasIndex(n => new { n.RecipientId, n.DedupKey }).IsUnique();
        m.Entity<Notification>().HasIndex(n => n.CreatedAt);
        m.Entity<Notification>().HasIndex(n => n.BatchId);
        m.Entity<Notification>().HasIndex(n => n.SenderId);
        m.Entity<Notification>().HasOne(n => n.Recipient).WithMany()
            .HasForeignKey(n => n.RecipientId).OnDelete(DeleteBehavior.Cascade);
        // Expéditeur facultatif : la suppression d'un compte conserve l'historique
        m.Entity<Notification>().HasOne(n => n.Sender).WithMany()
            .HasForeignKey(n => n.SenderId).OnDelete(DeleteBehavior.SetNull);
        m.Entity<NotificationDelivery>().HasOne(d => d.Notification).WithMany(n => n.Deliveries)
            .HasForeignKey(d => d.NotificationId).OnDelete(DeleteBehavior.Cascade);

        // Reglages par utilisateur : une seule valeur par couple utilisateur/cle
        m.Entity<AppSetting>().HasIndex(s => new { s.UserId, s.Key }).IsUnique();
        m.Entity<AppSetting>().HasOne(s => s.User).WithMany()
            .HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);

        // Videos : supprimer un joueur ou un clip supprime ses marqueurs (cascade)
        m.Entity<VideoClip>().HasOne(c => c.Player).WithMany(p => p.Videos)
            .HasForeignKey(c => c.PlayerId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<VideoMarker>().HasOne(x => x.Clip).WithMany(c => c.Markers)
            .HasForeignKey(x => x.ClipId).OnDelete(DeleteBehavior.Cascade);
        // Un clip decoupe survit a son parent : le lien est simplement coupe
        m.Entity<VideoClip>().HasOne(c => c.ParentClip).WithMany()
            .HasForeignKey(c => c.ParentClipId).OnDelete(DeleteBehavior.SetNull);
        m.Entity<VideoClip>().HasOne(c => c.UploadedBy).WithMany()
            .HasForeignKey(c => c.UploadedById).OnDelete(DeleteBehavior.Restrict);
        m.Entity<VideoMarker>().HasOne(x => x.CreatedBy).WithMany()
            .HasForeignKey(x => x.CreatedById).OnDelete(DeleteBehavior.Restrict);
        m.Entity<VideoClip>().HasIndex(c => c.PlayerId);
        m.Entity<VideoClip>().HasIndex(c => c.RecordedAt);
        m.Entity<VideoMarker>().HasIndex(x => new { x.ClipId, x.TimeSec });

        // Analyses IA : supprimer un clip supprime ses analyses (cascade)
        m.Entity<VideoAnalysis>().HasOne(a => a.Clip).WithMany(c => c.Analyses)
            .HasForeignKey(a => a.ClipId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<VideoAnalysis>().HasOne(a => a.CreatedBy).WithMany()
            .HasForeignKey(a => a.CreatedById).OnDelete(DeleteBehavior.Restrict);
        m.Entity<VideoAnalysis>().HasIndex(a => a.ClipId);

        // Assistant IA : historique lie a l'utilisateur, joueur effacable sans perdre la session
        m.Entity<AssistantSession>().HasOne(s => s.User).WithMany()
            .HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<AssistantSession>().HasOne(s => s.Player).WithMany()
            .HasForeignKey(s => s.PlayerId).OnDelete(DeleteBehavior.SetNull);
        m.Entity<AssistantSession>().HasIndex(s => s.UserId);

        // Publications : cascade avec le joueur, lien clip simplement coupe
        m.Entity<SocialPost>().HasOne(p => p.Player).WithMany()
            .HasForeignKey(p => p.PlayerId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<SocialPost>().HasOne(p => p.Clip).WithMany()
            .HasForeignKey(p => p.ClipId).OnDelete(DeleteBehavior.SetNull);
        m.Entity<SocialPost>().HasOne(p => p.CreatedBy).WithMany()
            .HasForeignKey(p => p.CreatedById).OnDelete(DeleteBehavior.Restrict);
        m.Entity<SocialPost>().HasIndex(p => p.PlayerId);

        // Historique quotidien : un instantane par joueur et par jour
        m.Entity<PlayerSnapshot>().HasIndex(s => new { s.PlayerId, s.Date }).IsUnique();
        m.Entity<PlayerSnapshot>().HasOne(s => s.Player).WithMany()
            .HasForeignKey(s => s.PlayerId).OnDelete(DeleteBehavior.Cascade);

        // Sondages : cascade avec le joueur et le sondage, un vote par votant
        m.Entity<Poll>().HasOne(p => p.Player).WithMany()
            .HasForeignKey(p => p.PlayerId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<Poll>().HasOne(p => p.CreatedBy).WithMany()
            .HasForeignKey(p => p.CreatedById).OnDelete(DeleteBehavior.Restrict);
        m.Entity<Poll>().HasIndex(p => p.PlayerId);
        m.Entity<PollOption>().HasOne(o => o.Poll).WithMany(p => p.Options)
            .HasForeignKey(o => o.PollId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<PollOption>().HasIndex(o => new { o.PollId, o.SortOrder });
        m.Entity<PollVote>().HasOne(v => v.Poll).WithMany(p => p.Votes)
            .HasForeignKey(v => v.PollId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<PollVote>().HasOne(v => v.Option).WithMany()
            .HasForeignKey(v => v.OptionId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<PollVote>().HasOne(v => v.Voter).WithMany()
            .HasForeignKey(v => v.VoterId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<PollVote>().HasIndex(v => new { v.PollId, v.VoterId }).IsUnique();

        // Tactique : les postes suivent la composition ; un joueur supprime
        // libere ses postes sans les supprimer
        m.Entity<Lineup>().HasOne(l => l.CreatedBy).WithMany()
            .HasForeignKey(l => l.CreatedById).OnDelete(DeleteBehavior.Restrict);
        m.Entity<LineupSlot>().HasOne(s => s.Lineup).WithMany(l => l.Slots)
            .HasForeignKey(s => s.LineupId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<LineupSlot>().HasOne(s => s.Player).WithMany()
            .HasForeignKey(s => s.PlayerId).OnDelete(DeleteBehavior.SetNull);
        m.Entity<LineupSlot>().HasIndex(s => new { s.LineupId, s.SlotIndex }).IsUnique();
        m.Entity<Lineup>().HasIndex(l => l.CreatedAt);
        m.Entity<Strategy>().HasOne(s => s.Lineup).WithMany()
            .HasForeignKey(s => s.LineupId).OnDelete(DeleteBehavior.SetNull);
        m.Entity<Strategy>().HasOne(s => s.CreatedBy).WithMany()
            .HasForeignKey(s => s.CreatedById).OnDelete(DeleteBehavior.Restrict);
        m.Entity<TrainingSession>().HasOne(s => s.Coach).WithMany()
            .HasForeignKey(s => s.CoachId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<TrainingSession>().HasIndex(s => s.Date);
    }
}
