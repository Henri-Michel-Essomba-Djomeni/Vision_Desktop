using Vision.Domain.Enums;
namespace Vision.Domain.Entities;

// Publication preparee pour un joueur : pack de promotion ou vitrine HTML generee
public class SocialPost
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlayerId { get; set; }
    public Player? Player { get; set; }
    public Guid? ClipId { get; set; }
    public VideoClip? Clip { get; set; }
    public SocialPlatform Platform { get; set; } = SocialPlatform.Pack;
    public string Caption { get; set; } = "";
    public SocialPostStatus Status { get; set; } = SocialPostStatus.Draft;
    public string? ExternalUrl { get; set; }
    public string? OutputPath { get; set; }
    public Guid CreatedById { get; set; }
    public User? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
