using EgeUltra.Core.Models;

namespace EgeUltra.Core.Exams;

public sealed record ScoreThreshold(int MinimumPrimary, int TestScore);

public sealed class ScoreConversionTable
{
    public required SubjectId SubjectId { get; init; }
    public required int Year { get; init; }
    public required string Source { get; init; }
    public required IReadOnlyList<ScoreThreshold> Thresholds { get; init; }

    public int? Convert(int primaryScore)
    {
        if (Thresholds.Count == 0) return null;
        return Thresholds.Where(threshold => primaryScore >= threshold.MinimumPrimary)
            .OrderByDescending(threshold => threshold.MinimumPrimary)
            .Select(threshold => (int?)threshold.TestScore).FirstOrDefault();
    }
}

public interface IScoreConversionProvider
{
    ScoreConversionTable? Get(SubjectId subjectId, int year);
}

public sealed class InMemoryScoreConversionProvider : IScoreConversionProvider
{
    private readonly Dictionary<(SubjectId, int), ScoreConversionTable> _tables = new();
    public void Add(ScoreConversionTable table) => _tables[(table.SubjectId, table.Year)] = table;
    public ScoreConversionTable? Get(SubjectId subjectId, int year) => _tables.GetValueOrDefault((subjectId, year));
}
