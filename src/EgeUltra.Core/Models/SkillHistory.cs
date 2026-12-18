using EgeUltra.Core.Abstractions;

namespace EgeUltra.Core.Models;

public sealed class SkillHistory : IEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProfileId { get; set; }
    public string TopicId { get; set; } = string.Empty;
    public SubjectId SubjectId { get; set; }
    public SkillStage PreviousStage { get; set; }
    public SkillStage NewStage { get; set; }
    public double Mastery { get; set; }
    public DateTime ChangedUtc { get; set; } = DateTime.UtcNow;
    public string Reason { get; set; } = string.Empty;
}
