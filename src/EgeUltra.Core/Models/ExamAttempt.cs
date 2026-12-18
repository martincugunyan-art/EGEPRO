using EgeUltra.Core.Abstractions;

namespace EgeUltra.Core.Models;

public sealed class ExamAttempt : IEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProfileId { get; set; }
    public string VariantId { get; set; } = string.Empty;
    public string VariantTitle { get; set; } = string.Empty;
    public SubjectId SubjectId { get; set; }
    public DateTime StartedUtc { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedUtc { get; set; }
    public int DurationSeconds { get; set; }
    public int PrimaryScore { get; set; }
    public int? TestScore { get; set; }
    public int MaxTestScore { get; set; } = 100;
    public int MaterialYear { get; set; }
    public string MaterialSource { get; set; } = string.Empty;
    public bool IsOfficialMaterial { get; set; }
    public string AnswersJson { get; set; } = "{}";
    public string ResultsJson { get; set; } = "[]";
}
