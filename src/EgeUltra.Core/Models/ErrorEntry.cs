using EgeUltra.Core.Abstractions;

namespace EgeUltra.Core.Models;

public sealed class ErrorEntry : IEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProfileId { get; set; }
    public string TaskId { get; set; } = string.Empty;
    public string TopicId { get; set; } = string.Empty;
    public SubjectId SubjectId { get; set; }
    public string Prompt { get; set; } = string.Empty;
    public string UserAnswer { get; set; } = string.Empty;
    public string CorrectAnswer { get; set; } = string.Empty;
    public string Explanation { get; set; } = string.Empty;
    public ErrorCategory Category { get; set; } = ErrorCategory.Unclassified;
    public ErrorStatus Status { get; set; } = ErrorStatus.NeedsReview;
    public int ReviewCount { get; set; }
    public int MistakeCount { get; set; } = 1;
    public int ConsecutiveCorrect { get; set; }
    public DateTime? NextReviewUtc { get; set; }
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime? LastReviewedUtc { get; set; }
}
