using Vision.Domain.Enums;
namespace Vision.Domain.Entities;

public class Evaluation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlayerId { get; set; }
    public Player? Player { get; set; }
    public Guid EvaluatorId { get; set; }
    public User? Evaluator { get; set; }
    public DateTime Date { get; set; }
    public EvaluationContext Context { get; set; }
    public string? Comment { get; set; }
    public List<EvaluationScore> Scores { get; set; } = new();
}

public class EvaluationScore
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EvaluationId { get; set; }
    public Evaluation? Evaluation { get; set; }
    public AttributeKey Attribute { get; set; }
    public int Value { get; set; } // 0 a 100
}
