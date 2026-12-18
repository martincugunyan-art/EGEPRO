using EgeUltra.Core.Abstractions;

namespace EgeUltra.Core.Models;

public sealed class StudyMission : IEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProfileId { get; set; }
    public DateTime PlanDate { get; set; }
    public SubjectId? SubjectId { get; set; }
    public string TopicId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Goal { get; set; } = string.Empty;
    public int PlannedMinutes { get; set; }
    public int TaskCount { get; set; }
    public int CompletedTaskCount { get; set; }
    public MissionStatus Status { get; set; } = MissionStatus.Planned;
    public int XpReward { get; set; }
    public bool RewardGranted { get; set; }
    public int SortOrder { get; set; }
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}
