using EgeUltra.Adaptive.Placement;
using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Content;
using EgeUltra.Core.Exams;
using EgeUltra.Core.Models;

namespace EgeUltra.Adaptive.Services;

public sealed record SubjectDashboard(SubjectId SubjectId, string Title, string ColorHex, double Mastery, int Attempts, string NextTopicId, string NextTopicTitle);
public sealed record DashboardSnapshot(
    UserProfile Profile,
    DateTime CurrentDate,
    int DaysToExam,
    double CourseProgress,
    int ReadinessPercent,
    IReadOnlyList<SubjectDashboard> Subjects,
    IReadOnlyList<StudyMission> TodayMissions,
    IReadOnlyList<TopicProgress> WeakTopics,
    IReadOnlyList<ErrorEntry> UpcomingReviews,
    int ErrorBookCount,
    BossDefinition? NextBoss,
    IReadOnlyList<ExamAttempt> RecentExams,
    IReadOnlyList<SubjectForecast> Forecasts,
    string? ContinueTopicId,
    string ProgressExplanation)
{
    public int TotalAttempts { get; init; }
    public string ContinueTopicTitle { get; init; } = string.Empty;
    public IReadOnlyList<TaskAttempt> RecentAttempts { get; init; } = Array.Empty<TaskAttempt>();
    public IReadOnlyList<Achievement> Achievements { get; init; } = Array.Empty<Achievement>();
}

public sealed class DashboardService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IContentCatalog _catalog;
    private readonly IClock _clock;
    private readonly ScorePredictor _predictor;
    private readonly PlacementEngine _placement;

    public DashboardService(IUnitOfWork unitOfWork, IContentCatalog catalog, IClock clock, ScorePredictor predictor, PlacementEngine placement)
    {
        _unitOfWork = unitOfWork;
        _catalog = catalog;
        _clock = clock;
        _predictor = predictor;
        _placement = placement;
    }

    public async Task<DashboardSnapshot> GetAsync(Guid profileId, CancellationToken cancellationToken = default)
    {
        var profile = await _unitOfWork.Repository<UserProfile>().GetByIdAsync(profileId, cancellationToken)
            ?? throw new KeyNotFoundException("Profile was not found.");
        var progress = (await _unitOfWork.Repository<TopicProgress>().GetAllAsync(cancellationToken)).Where(item => item.ProfileId == profileId).ToArray();
        var attempts = (await _unitOfWork.Repository<TaskAttempt>().GetAllAsync(cancellationToken)).Where(item => item.ProfileId == profileId).ToArray();
        var achievements = (await _unitOfWork.Repository<Achievement>().GetAllAsync(cancellationToken)).Where(item => item.ProfileId == profileId).OrderByDescending(item => item.UnlockedUtc).ToArray();
        var errors = (await _unitOfWork.Repository<ErrorEntry>().GetAllAsync(cancellationToken)).Where(item => item.ProfileId == profileId && item.Status != ErrorStatus.Resolved).ToArray();
        var missions = (await _unitOfWork.Repository<StudyMission>().GetAllAsync(cancellationToken)).Where(item => item.ProfileId == profileId && DateOnly.FromDateTime(item.PlanDate) == _clock.Today).OrderBy(item => item.SortOrder).ToArray();
        var exams = (await _unitOfWork.Repository<ExamAttempt>().GetAllAsync(cancellationToken)).Where(item => item.ProfileId == profileId && item.CompletedUtc.HasValue).OrderByDescending(item => item.CompletedUtc).ToArray();
        var battles = (await _unitOfWork.Repository<BossBattle>().GetAllAsync(cancellationToken)).Where(item => item.ProfileId == profileId && item.Passed).Select(item => item.BossId).ToHashSet(StringComparer.Ordinal);
        var forecasts = await _predictor.PredictAsync(profileId, cancellationToken);
        var subjects = new List<SubjectDashboard>();
        foreach (var subject in _catalog.Subjects)
        {
            var topics = subject.Topics.OrderBy(topic => topic.Order).ToArray();
            var mastery = topics.Average(topic => progress.FirstOrDefault(item => item.TopicId == topic.Id)?.Mastery ?? 0);
            var next = _placement.RecommendNext(subject.Subject.Id, _catalog, progress);
            subjects.Add(new SubjectDashboard(subject.Subject.Id, subject.Subject.Name, subject.Subject.ColorHex, mastery,
                attempts.Count(attempt => attempt.SubjectId == subject.Subject.Id), next.Id, next.Title));
        }
        var allTopics = _catalog.Subjects.SelectMany(subject => subject.Topics).ToArray();
        var courseProgress = allTopics.Average(topic => progress.FirstOrDefault(item => item.TopicId == topic.Id)?.Mastery ?? 0);
        var weak = progress.Where(item => item.Mastery < 0.6).OrderBy(item => item.Mastery).Take(5).ToArray();
        var nextBoss = _catalog.Subjects.SelectMany(subject => subject.Bosses).FirstOrDefault(boss => !battles.Contains(boss.Id));
        var continueTopic = progress.OrderByDescending(item => item.LastPracticedUtc).FirstOrDefault()?.TopicId ?? subjects.First().NextTopicId;
        var days = Math.Max(0, (profile.ExamDate.Date - _clock.Today.ToDateTime(TimeOnly.MinValue)).Days);
        var readiness = (int)Math.Round(Math.Clamp(courseProgress * 100, 0, 100));
        var explanation = "Проценты рассчитаны по mastery реальных попыток по всем темам каталога; это прогресс курса, не гарантированный прогноз экзамена.";
        return new DashboardSnapshot(profile, _clock.UtcNow, days, courseProgress, readiness, subjects, missions, weak,
            errors.Where(error => error.NextReviewUtc.HasValue).OrderBy(error => error.NextReviewUtc).Take(5).ToArray(), errors.Length,
            nextBoss, exams.Take(5).ToArray(), forecasts, continueTopic, explanation)
        {
            TotalAttempts = attempts.Length,
            ContinueTopicTitle = _catalog.FindTopic(continueTopic)?.Title ?? continueTopic,
            RecentAttempts = attempts,
            Achievements = achievements
        };
    }
}
