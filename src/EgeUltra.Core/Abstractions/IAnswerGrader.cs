using EgeUltra.Core.Content;

namespace EgeUltra.Core.Abstractions;

public sealed record GradeResult(
    bool IsCorrect,
    string NormalizedAnswer,
    string Feedback,
    bool RequiresHumanReview = false)
{
    public static GradeResult PendingReview(string feedback) => new(false, string.Empty, feedback, true);
}

public interface IAnswerGrader
{
    GradeResult Grade(LearningTask task, string? answer);
}
