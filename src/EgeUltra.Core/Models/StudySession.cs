using EgeUltra.Core.Abstractions;

namespace EgeUltra.Core.Models;

public sealed class StudySession : IEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProfileId { get; set; }
    public DateTime StartedUtc { get; set; } = DateTime.UtcNow;
    public DateTime? EndedUtc { get; set; }
    public int Minutes { get; set; }
    public int TasksCompleted { get; set; }
    public int XpEarned { get; set; }
    public string Notes { get; set; } = string.Empty;
}
