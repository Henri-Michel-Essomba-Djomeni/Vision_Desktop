using Vision.Domain.Enums;
namespace Vision.Domain.Entities;

// Clip video d'un joueur : fichier dans le dossier media, metadonnees en base
public class VideoClip
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlayerId { get; set; }
    public Player? Player { get; set; }
    public string Title { get; set; } = "";
    public string FilePath { get; set; } = "";
    public string? ThumbnailPath { get; set; }
    public double DurationSec { get; set; }
    public DateTime RecordedAt { get; set; } = DateTime.UtcNow;
    public VideoSource Source { get; set; } = VideoSource.Import;
    public Guid UploadedById { get; set; }
    public User? UploadedBy { get; set; }
    public bool ConsentConfirmed { get; set; }
    public string? ConsentNote { get; set; }
    public bool IsBestMoment { get; set; }
    // Visible dans l'espace du joueur (modifie par le staff)
    public bool VisibleToPlayer { get; set; }
    public Guid? ParentClipId { get; set; }
    public VideoClip? ParentClip { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<VideoMarker> Markers { get; set; } = new();
    public List<VideoAnalysis> Analyses { get; set; } = new();
}

// Repere pose sur un clip (dribble, passe, tir...) avec note libre possible
public class VideoMarker
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ClipId { get; set; }
    public VideoClip? Clip { get; set; }
    public double TimeSec { get; set; }
    public VideoMarkerType Type { get; set; } = VideoMarkerType.Note;
    public string? Note { get; set; }
    public Guid CreatedById { get; set; }
    public User? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

// Analyse IA qualitative d'un clip (images extraites + reponse JSON brute)
public class VideoAnalysis
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ClipId { get; set; }
    public VideoClip? Clip { get; set; }
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
    public string Model { get; set; } = "";
    public VideoAnalysisStatus Status { get; set; } = VideoAnalysisStatus.Pending;
    public string Summary { get; set; } = "";
    public string RawJson { get; set; } = "";
    public int FramesCount { get; set; }
    public bool IsDemo { get; set; }
    public string? ErrorMessage { get; set; }
    public Guid CreatedById { get; set; }
    public User? CreatedBy { get; set; }
}
