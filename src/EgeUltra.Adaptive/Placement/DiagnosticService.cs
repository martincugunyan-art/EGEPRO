using EgeUltra.Adaptive.Services;
using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Content;
using EgeUltra.Core.Diagnostics;
using EgeUltra.Core.Models;

namespace EgeUltra.Adaptive.Placement;

public sealed class DiagnosticService
{
    private readonly IContentCatalog _catalog;
    private readonly LearningOrchestrator _orchestrator;
    private readonly PlacementEngine _placement;
    private readonly IClock _clock;
    private readonly DiagnosticReadService _readService;

    public DiagnosticService(IContentCatalog catalog, LearningOrchestrator orchestrator, PlacementEngine placement, IClock clock, DiagnosticReadService readService)
    {
        _catalog = catalog;
        _orchestrator = orchestrator;
        _placement = placement;
        _clock = clock;
        _readService = readService;
    }

    public DiagnosticSession CreateSession(Guid profileId)
    {
        var questions = Enum.GetValues<SubjectId>()
            .SelectMany(subject => _catalog.GetSubject(subject).Tasks
                .Where(task => task.Difficulty <= Difficulty.Basic && !task.RequiresHumanReview)
                .OrderBy(task => _catalog.FindTopic(task.TopicId)?.Order ?? int.MaxValue)
                .ThenBy(task => task.Difficulty)
                .ThenBy(task => task.Id, StringComparer.Ordinal)
                .Take(3))
            .ToArray();
        if (questions.Length < 3)
            throw new InvalidOperationException("Not enough foundation tasks for diagnostics.");
        return new DiagnosticSession { ProfileId = profileId, Questions = questions, StartedUtc = _clock.UtcNow };
    }

    public async Task<DiagnosticResult> SubmitAsync(DiagnosticSession session, IReadOnlyDictionary<string, string> answers, CancellationToken cancellationToken = default)
    {
        var submissions = new List<(LearningTask Task, LearningSubmissionResult Result)>();
        foreach (var question in session.Questions)
        {
            answers.TryGetValue(question.Id, out var answer);
            var result = await _orchestrator.SubmitAnswerAsync(session.ProfileId, question.Id, answer, 60, 0, cancellationToken);
            submissions.Add((question, result));
        }

        var subjectResults = new List<SubjectDiagnosis>();
        foreach (var subject in Enum.GetValues<SubjectId>())
        {
            var subjectSubmissions = submissions.Where(item => item.Task.SubjectId == subject).ToArray();
            if (subjectSubmissions.Length == 0) continue;
            var topicGroups = subjectSubmissions.GroupBy(item => item.Task.TopicId);
            var diagnoses = new List<TopicDiagnosis>();
            foreach (var group in topicGroups)
            {
                var topic = _catalog.FindTopic(group.Key)!;
                var correct = group.Count(item => item.Result.Grade.IsCorrect);
                var needsFoundation = correct < group.Count() || topic.PrerequisiteIds.Count > 0 && group.Any(item => !item.Result.Grade.IsCorrect);
                diagnoses.Add(new TopicDiagnosis(
                    topic.Id,
                    topic.Title,
                    correct,
                    group.Count(),
                    needsFoundation,
                    needsFoundation ? "Сначала повтори фундамент и реши подтверждающее задание." : "Можно переходить к следующей теме, продолжая практику."));
            }
            var score = subjectSubmissions.Average(item => item.Result.Grade.IsCorrect ? 100 : 0);
            var progress = (await _readService.GetProgressAsync(session.ProfileId, cancellationToken)).Where(item => item.SubjectId == subject).ToArray();
            var next = _placement.RecommendNext(subject, _catalog, progress);
            subjectResults.Add(new SubjectDiagnosis(
                subject,
                score,
                score >= 80 ? "Уверенная база" : score >= 50 ? "Есть база, нужна систематизация" : "Начинаем с нуля",
                diagnoses,
                next.Id,
                next.Title));
        }
        var summary = subjectResults.All(subject => subject.Score >= 80)
            ? "Фундамент в целом сформирован. Продолжаем экзаменационную практику и повторение."
            : "План построен от найденных пробелов: сначала фундамент, затем подтверждающая практика и только после неё сложные задания.";
        return new DiagnosticResult(session.ProfileId, _clock.UtcNow, subjectResults, summary);
    }

}
