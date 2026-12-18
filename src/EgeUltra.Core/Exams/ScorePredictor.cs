using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Models;

namespace EgeUltra.Core.Exams;

public sealed record SubjectForecast(
    SubjectId SubjectId,
    int CompletedExams,
    double AveragePrimary,
    double AverageTest,
    double? PredictedMinimum,
    double? PredictedMaximum,
    double Confidence,
    string Trend,
    IReadOnlyList<string> StrongTopics,
    IReadOnlyList<string> WeakTopics,
    string Warning);

public sealed class ScorePredictor
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IContentCatalog _catalog;

    public ScorePredictor(IUnitOfWork unitOfWork, IContentCatalog catalog)
    {
        _unitOfWork = unitOfWork;
        _catalog = catalog;
    }

    public async Task<IReadOnlyList<SubjectForecast>> PredictAsync(Guid profileId, CancellationToken cancellationToken = default)
    {
        var exams = (await _unitOfWork.Repository<ExamAttempt>().GetAllAsync(cancellationToken))
            .Where(exam => exam.ProfileId == profileId && exam.CompletedUtc.HasValue)
            .OrderBy(exam => exam.CompletedUtc).ToArray();
        var progress = (await _unitOfWork.Repository<TopicProgress>().GetAllAsync(cancellationToken))
            .Where(item => item.ProfileId == profileId).ToArray();
        var result = new List<SubjectForecast>();
        foreach (var subject in Enum.GetValues<SubjectId>())
        {
            var subjectExams = exams.Where(exam => exam.SubjectId == subject).ToArray();
            var withTest = subjectExams.Where(exam => exam.TestScore.HasValue).ToArray();
            var primaryAverage = subjectExams.Length == 0 ? 0 : subjectExams.Average(exam => exam.PrimaryScore);
            var strong = progress.Where(item => item.SubjectId == subject && item.Mastery >= 0.78).OrderByDescending(item => item.Mastery).Take(3)
                .Select(item => _catalog.FindTopic(item.TopicId)?.Title ?? item.TopicId).ToArray();
            var weak = progress.Where(item => item.SubjectId == subject && item.Mastery < 0.55).OrderBy(item => item.Mastery).Take(3)
                .Select(item => _catalog.FindTopic(item.TopicId)?.Title ?? item.TopicId).ToArray();
            if (withTest.Length < 3)
            {
                result.Add(new SubjectForecast(subject, subjectExams.Length, primaryAverage, 0, null, null, 0,
                    "Недостаточно данных", strong, weak,
                    $"Нужны минимум три завершённых пробника с официально импортированной таблицей перевода баллов. Сейчас с тестовыми баллами: {withTest.Length}. Прогноз не вычисляется."));
                continue;
            }
            var values = withTest.Select(exam => exam.TestScore!.Value).ToArray();
            var mean = values.Average();
            var variance = values.Average(value => (value - mean) * (value - mean));
            var deviation = Math.Sqrt(variance);
            var spread = Math.Max(4, deviation);
            var confidence = Math.Clamp(0.35 + withTest.Length * 0.1 - deviation / 100, 0.2, 0.9);
            var trend = values.Length >= 2 && values[^1] > values[0] ? "Рост" : values.Length >= 2 && values[^1] < values[0] ? "Снижение" : "Стабильно";
            result.Add(new SubjectForecast(subject, subjectExams.Length, primaryAverage, mean,
                Math.Max(0, mean - spread), Math.Min(100, mean + spread), confidence, trend, strong, weak,
                "Диапазон — статистическая оценка по имеющимся пробникам, не гарантия результата. Сложность вариантов и критерии должны быть сопоставимы."));
        }
        return result;
    }
}
