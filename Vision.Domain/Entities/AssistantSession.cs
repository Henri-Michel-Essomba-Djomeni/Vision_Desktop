using Vision.Domain.Enums;
namespace Vision.Domain.Entities;

// Session d'assistant IA par role : historique des conseils generes par un utilisateur
public class AssistantSession
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public User? User { get; set; }
    public Guid? PlayerId { get; set; }
    public Player? Player { get; set; }
    public UserRole Role { get; set; }
    public string TemplateKey { get; set; } = "";
    public string Prompt { get; set; } = "";
    public string ResultJson { get; set; } = "";
    public string Provider { get; set; } = "";
    public string Model { get; set; } = "";
    public bool IsDemo { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
