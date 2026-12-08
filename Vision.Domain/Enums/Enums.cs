namespace Vision.Domain.Enums;

public enum Position { Goalkeeper, CentreBack, FullBack, DefensiveMid, CentralMid, AttackingMid, Winger, Striker }
public enum Foot { Left, Right, Both }
public enum PlayerStatus { Tracked, InSquad, Shortlisted, Archived }
public enum EvaluationContext { Match, Training, Video }
public enum ClubLevel { Academy, Amateur, Professional, Elite }
public enum CareerEntryType { Youth, Permanent, Loan, FreeTransfer }
public enum InjurySeverity { Minor, Moderate, Severe }
public enum GoalCategory { Sporting, Physical, Education, Contract }
public enum GoalStatus { InProgress, Achieved, Abandoned }
public enum UserRole
{
    Admin,
    President,
    VicePresident,
    HeadCoach,
    GoalkeeperCoach,
    DefenderCoach,
    MidfieldCoach,
    AttackerCoach,
    FitnessCoach,
    Doctor,
    Scout,
    Analyst,
    Player
}
public enum Recommendation { Recruit, FollowClosely, Observe, Discard, CompleteData }
public enum PlayerProfile { Gem, ConfirmedElite, RisingProspect, ReliableStarter, RotationPlayer, LimitedProfile }
public enum RiskLevel { Low, Moderate, High }

public enum AttributeKey
{
    // Techniques
    Finishing, Passing, Dribbling, BallControl, Crossing,
    // Physiques
    Pace, Stamina, Strength, Agility, Jumping,
    // Mentaux
    Vision, Decisions, Composure, WorkRate, Leadership,
    // Defensifs
    Tackling, Marking, Interception,
    // Gardien
    Reflexes, Handling, AerialCommand, Distribution
}

public enum NotificationType
{
    ContractExpiring,
    InjuryReturn,
    LowConfidence,
    NewEvaluation,
    TrainingSession,
    LineupPublished,
    VideoAnalysisDone,
    PollOpened,
    Message,
    Instruction
}

public enum NotificationChannel { InApp, Telegram, Email }

public enum NotificationPriority { Low, Normal, High, Urgent }

public enum NotificationTargetKind
{
    None,
    Player,
    Contract,
    Injury,
    Evaluation,
    Match,
    TrainingSession,
    Lineup,
    Video,
    Poll
}

public enum NotificationDeliveryStatus { Pending, Sent, Failed, Read }

public enum VideoSource { Import, Cut }

public enum VideoMarkerType { Dribble, Pass, Shot, Defense, Goal, Mistake, Note }

public enum VideoAnalysisStatus { Pending, Done, Failed }

public enum SocialPlatform { Pack, Showcase, YouTube }

public enum SocialPostStatus { Draft, Ready, Published, Failed }

public enum FormationCode { Four333, Four442, Four231, Three532, Five323, Four151 }

public enum LineupStatus { Draft, Proposal, Published }

public enum StrategyVisibility { Staff, Squad }

public enum TrainingType { Tactical, Physical, Technical, Recovery }
