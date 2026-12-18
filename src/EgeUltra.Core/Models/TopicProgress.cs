using EgeUltra.Core.Abstractions;

namespace EgeUltra.Core.Models;

public sealed class TopicProgress : IEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProfileId { get; set; }
    public string TopicId { get; set; } = string.Empty;
    public SubjectId SubjectId { get; set; }
    public SkillStage Stage { get; set; } = SkillStage.NotStarted;
    public double Mastery { get; set; }
    public int Attempts { get; set; }
    public int CorrectAttempts { get; set; }
    public int HintsUsed { get; set; }
    public int TotalSeconds { get; set; }
    public DateTime? LastPracticedUtc { get; set; }
    public DateTime? MasteredUtc { get; set; }
    public double RetentionScore { get; set; }
}
