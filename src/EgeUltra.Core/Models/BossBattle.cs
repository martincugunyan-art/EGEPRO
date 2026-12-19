using EgeUltra.Core.Abstractions;

namespace EgeUltra.Core.Models;

public sealed class BossBattle : IEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProfileId { get; set; }
    public string BossId { get; set; } = string.Empty;
    public SubjectId SubjectId { get; set; }
    public DateTime StartedUtc { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedUtc { get; set; }
    public int Score { get; set; }
    public int MaxScore { get; set; }
    public bool Passed { get; set; }
    public int AttemptsUsed { get; set; }
    public int XpAwarded { get; set; }
    public string AnswersJson { get; set; } = "[]";
}
