using EgeUltra.Core.Abstractions;

namespace EgeUltra.Core.Models;

public sealed class CalendarEntry : IEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProfileId { get; set; }
    public DateTime ScheduledDate { get; set; }
    public string Title { get; set; } = string.Empty;
    public SubjectId? SubjectId { get; set; }
    public string TopicId { get; set; } = string.Empty;
    public Guid? MissionId { get; set; }
    public int PlannedMinutes { get; set; }
    public bool IsCompleted { get; set; }
    public bool IsCustom { get; set; }
    public string Notes { get; set; } = string.Empty;
}
