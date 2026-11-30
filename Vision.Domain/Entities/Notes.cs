namespace Vision.Domain.Entities;

public class PlayerNote
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlayerId { get; set; }
    public Player? Player { get; set; }
    public Guid AuthorId { get; set; }
    public User? Author { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string Content { get; set; } = "";
    public string? VideoPath { get; set; }
    public int? VideoTimestampSec { get; set; }
}

public class Shortlist
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public Guid OwnerId { get; set; }
    public User? Owner { get; set; }
    public List<ShortlistItem> Items { get; set; } = new();
}

public class ShortlistItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ShortlistId { get; set; }
    public Shortlist? Shortlist { get; set; }
    public Guid PlayerId { get; set; }
    public Player? Player { get; set; }
    public DateTime AddedAt { get; set; } = DateTime.UtcNow;
    public string? Reason { get; set; }
}
