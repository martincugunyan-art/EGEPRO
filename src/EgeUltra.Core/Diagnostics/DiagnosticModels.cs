using EgeUltra.Core.Content;
using EgeUltra.Core.Models;

namespace EgeUltra.Core.Diagnostics;

public sealed class DiagnosticSession
{
    public required Guid ProfileId { get; init; }
    public required IReadOnlyList<LearningTask> Questions { get; init; }
    public DateTime StartedUtc { get; init; } = DateTime.UtcNow;
    public Dictionary<string, string> Answers { get; } = new(StringComparer.Ordinal);
}

public sealed record TopicDiagnosis(
    string TopicId,
    string TopicTitle,
    int Correct,
    int Total,
    bool NeedsFoundation,
    string Recommendation);

public sealed record SubjectDiagnosis(
    SubjectId SubjectId,
    double Score,
    string LevelLabel,
    IReadOnlyList<TopicDiagnosis> Topics,
    string RecommendedTopicId,
    string RecommendedTopicTitle);

public sealed record DiagnosticResult(
    Guid ProfileId,
    DateTime CompletedUtc,
    IReadOnlyList<SubjectDiagnosis> Subjects,
    string Summary)
{
    public double OverallScore => Subjects.Count == 0 ? 0 : Subjects.Average(subject => subject.Score);
}
