using EgeUltra.Core.Content;
using EgeUltra.Core.Models;

namespace EgeUltra.Core.Exams;

public sealed class ExamVariant
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public required SubjectId SubjectId { get; init; }
    public required MaterialMetadata Material { get; init; }
    public required IReadOnlyList<LearningTask> Tasks { get; init; }
    public int TimeLimitSeconds { get; init; } = 3600;
    public bool IsOfficial => Material.IsOfficial;
}

public sealed class ExamSession
{
    public required Guid ProfileId { get; init; }
    public required Guid AttemptId { get; init; }
    public required ExamVariant Variant { get; init; }
    public DateTime StartedUtc { get; init; }
    public int CurrentIndex { get; set; }
    public Dictionary<string, string> Answers { get; } = new(StringComparer.Ordinal);
    public bool IsCompleted { get; set; }
    public LearningTask? CurrentTask => IsCompleted || CurrentIndex >= Variant.Tasks.Count ? null : Variant.Tasks[CurrentIndex];
    public int RemainingSeconds(DateTime utcNow) => Math.Max(0, Variant.TimeLimitSeconds - (int)Math.Floor((utcNow - StartedUtc).TotalSeconds));
}

public sealed record ExamQuestionResult(string TaskId, string Answer, bool IsCorrect, bool RequiresHumanReview, int AwardedPoints, int MaxPoints, string Feedback)
{
    public string StatusText => RequiresHumanReview ? "Требует эксперта" : IsCorrect ? "Верно" : "Ошибка";
    public string PointsText => $"{AwardedPoints} / {MaxPoints}";
    public string Prompt { get; init; } = string.Empty;
    public string CorrectAnswer { get; init; } = string.Empty;
    public string Explanation { get; init; } = string.Empty;
    public IReadOnlyList<string> SolutionSteps { get; init; } = Array.Empty<string>();
    public string CorrectAnswerLabel => RequiresHumanReview ? "Ориентир для экспертной проверки" : "Правильный ответ";
}
public sealed record ExamCompletionResult(Guid AttemptId, int PrimaryScore, int MaxPrimaryScore, int? TestScore, int AnsweredCount, int TotalCount, IReadOnlyList<ExamQuestionResult> Questions, string Warning);

public sealed class ExamVariantImportDocument
{
    public string VariantKey { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public SubjectId SubjectId { get; set; }
    public int MaterialYear { get; set; }
    public string Source { get; set; } = string.Empty;
    public string SpecificationVersion { get; set; } = string.Empty;
    public bool IsOfficial { get; set; }
    public int TimeLimitSeconds { get; set; } = 3600;
    public List<ImportedTask> Tasks { get; set; } = new();
}

public sealed class ImportedTask
{
    public string Id { get; set; } = string.Empty;
    public string TopicId { get; set; } = string.Empty;
    public string Prompt { get; set; } = string.Empty;
    public AnswerKind AnswerKind { get; set; } = AnswerKind.Text;
    public Difficulty Difficulty { get; set; } = Difficulty.Intermediate;
    public string CorrectAnswer { get; set; } = string.Empty;
    public List<string> AcceptedAnswers { get; set; } = new();
    public List<string> Choices { get; set; } = new();
    public string Hint { get; set; } = string.Empty;
    public string Explanation { get; set; } = string.Empty;
    public List<string> SolutionSteps { get; set; } = new();
    public int ScoreWeight { get; set; } = 1;
    public int EstimatedSeconds { get; set; } = 120;
}
