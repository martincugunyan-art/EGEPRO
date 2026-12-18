using EgeUltra.Core.Abstractions;

namespace EgeUltra.Core.Models;

public sealed class TaskAttempt : IEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProfileId { get; set; }
    public string TaskId { get; set; } = string.Empty;
    public string TopicId { get; set; } = string.Empty;
    public SubjectId SubjectId { get; set; }
    public string Answer { get; set; } = string.Empty;
    public bool IsCorrect { get; set; }
    public bool RequiresHumanReview { get; set; }
    public int AttemptNumber { get; set; }
    public int Seconds { get; set; }
    public int HintsUsed { get; set; }
    public int XpAwarded { get; set; }
    public Difficulty Difficulty { get; set; }
    public ErrorCategory? ErrorCategory { get; set; }
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}
