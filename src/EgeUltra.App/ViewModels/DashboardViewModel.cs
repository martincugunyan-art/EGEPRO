using System.Globalization;
using EgeUltra.Adaptive.Planning;
using EgeUltra.Adaptive.Services;
using EgeUltra.App.Services;
using EgeUltra.Core.Models;

namespace EgeUltra.App.ViewModels;

public sealed record DashboardTrendPoint(string Label, DateTime Date, int Attempts, int CorrectAttempts);

/// <summary>An honest, rule-based observation computed from the persisted dashboard snapshot.</summary>
public sealed record DashboardInsight(string Title, string Text);

public sealed class DashboardViewModel : ViewModelBase
{
    private readonly DashboardService _dashboard;
    private readonly DailyPlanner _planner;
    private readonly MainViewModel _main;
    private readonly INavigationService _navigation;
    private DashboardSnapshot? _snapshot;

    public DashboardViewModel(DashboardService dashboard, DailyPlanner planner, MainViewModel main, INavigationService navigation)
    {
        _dashboard = dashboard; _planner = planner; _main = main; _navigation = navigation;
        StartCommand = SafeCommand(StartAsync);
        ContinueCommand = SafeCommand(() => _navigation.NavigateAsync("Lesson", Snapshot?.ContinueTopicId));
        ZeroCommand = SafeCommand(() => _navigation.NavigateAsync("Diagnostics"));
        SubjectsCommand = SafeCommand(() => _navigation.NavigateAsync("Skills"));
        AiCommand = SafeCommand(() => _navigation.NavigateAsync("AiTutor"));
        ExamCommand = SafeCommand(() => _navigation.NavigateAsync("Exam"));
        ProgressCommand = SafeCommand(() => _navigation.NavigateAsync("Progress"));
        OpenPlanCommand = SafeCommand(() => _navigation.NavigateAsync("Plan"));
        OpenErrorsCommand = SafeCommand(() => _navigation.NavigateAsync("Errors"));
        OpenBossesCommand = SafeCommand(() => _navigation.NavigateAsync("Bosses"));
        ShopCommand = SafeCommand(() => _navigation.NavigateAsync("Shop"));
        RefreshCommand = SafeCommand(() => LoadAsync());
        OpenSubjectCommand = new RelayCommand<SubjectDashboard>(subject =>
        {
            if (subject is not null) _ = RunSafeAsync(() => _navigation.NavigateAsync("Skills", subject.SubjectId));
        });
        OpenTopicCommand = new RelayCommand<string>(topic =>
        {
            if (!string.IsNullOrWhiteSpace(topic)) _ = RunSafeAsync(() => _navigation.NavigateAsync("Lesson", topic));
        });
    }

    public DashboardSnapshot? Snapshot { get => _snapshot; private set => SetProperty(ref _snapshot, value); }
    public string Greeting => $"Привет, {Snapshot?.Profile.DisplayName ?? "Ученик"}!";
    public string CurrentDate => Snapshot?.CurrentDate.ToString("dd MMMM yyyy, dddd", CultureInfo.GetCultureInfo("ru-RU")) ?? string.Empty;
    public string ExamCountdown => Snapshot is null ? string.Empty : $"До экзамена: {Snapshot.DaysToExam} дн. · цель {Snapshot.Profile.TargetScore}+";
    public string LevelText => Snapshot is null ? string.Empty : $"Уровень {Snapshot.Profile.Level} · {Snapshot.Profile.Xp} XP";
    public string CourseProgressValue => Snapshot is null ? "—" : $"{Snapshot.ReadinessPercent}%";
    public string AttemptsValue => Snapshot is null ? "—" : Snapshot.TotalAttempts.ToString();
    /// <summary>Distinct catalog tasks that were actually answered correctly at least once.</summary>
    public string CompletedTasksValue => Snapshot is null
        ? "—"
        : Snapshot.RecentAttempts.Where(attempt => attempt.IsCorrect).Select(attempt => attempt.TaskId).Distinct().Count().ToString();
    public string CompletedTasksCaption => Snapshot is null
        ? string.Empty
        : $"{Snapshot.RecentAttempts.Select(attempt => attempt.TaskId).Distinct().Count()} уникальных заданий в практике";
    /// <summary>Sum of the real seconds recorded on saved attempts.</summary>
    public string StudyTimeValue => Snapshot is null ? "—" : FormatStudyTime(Snapshot.RecentAttempts.Sum(attempt => attempt.Seconds));
    public string StudyTimeCaption => Snapshot is null
        ? string.Empty
        : $"{Snapshot.TotalAttempts} сохранённых попыток";
    public string StreakValue => Snapshot is null ? "—" : $"{Snapshot.Profile.StreakDays} дн.";
    public string ErrorsValue => Snapshot is null ? "—" : Snapshot.ErrorBookCount.ToString();
    public string XpValue => Snapshot is null ? "—" : $"{Snapshot.Profile.Xp:N0} XP";
    public string LevelValue => Snapshot is null ? "—" : $"Уровень {Snapshot.Profile.Level}";
    public IReadOnlyList<Achievement> Achievements => Snapshot?.Achievements ?? Array.Empty<Achievement>();
    public IReadOnlyList<Achievement> TopAchievements => Achievements.Take(3).ToArray();
    /// <summary>Three most relevant missions keep the bottom row balanced; the rest stay in the plan screen.</summary>
    public IReadOnlyList<StudyMission> TopMissions => Snapshot?.TodayMissions.Take(3).ToArray() ?? Array.Empty<StudyMission>();
    public string MissionsOverflowText
    {
        get
        {
            var total = Snapshot?.TodayMissions.Count ?? 0;
            return total > 3 ? $"и ещё {total - 3} в плане на сегодня" : string.Empty;
        }
    }
    public bool HasMissionOverflow => (Snapshot?.TodayMissions.Count ?? 0) > 3;
    public IReadOnlyList<DashboardTrendPoint> AttemptTrend => BuildAttemptTrend();
    public bool HasAchievements => Achievements.Count > 0;
    public bool HasAttemptData => Snapshot?.TotalAttempts > 0;
    public double DailyProgress
    {
        get
        {
            if (Snapshot is not { } snapshot) return 0;
            var planned = snapshot.TodayMissions.Sum(mission => mission.TaskCount);
            var completed = snapshot.TodayMissions.Sum(mission => mission.CompletedTaskCount);
            return planned <= 0 ? 0 : Math.Clamp((double)completed / planned, 0, 1);
        }
    }
    public string DailyProgressText
    {
        get
        {
            if (Snapshot is not { } snapshot) return string.Empty;
            var planned = snapshot.TodayMissions.Sum(mission => mission.TaskCount);
            var completed = snapshot.TodayMissions.Sum(mission => mission.CompletedTaskCount);
            var minutes = snapshot.TodayMissions.Sum(mission => mission.PlannedMinutes);
            return $"{completed} из {planned} заданий · {minutes} мин";
        }
    }
    public string AttemptSummaryText
    {
        get
        {
            var trend = AttemptTrend;
            var attempts = trend.Sum(point => point.Attempts);
            var correct = trend.Sum(point => point.CorrectAttempts);
            return $"7 дней · {attempts} попыток · {correct} правильных";
        }
    }
    public string FocusInsightText
    {
        get
        {
            var trend = AttemptTrend;
            var attempts = trend.Sum(point => point.Attempts);
            if (attempts == 0) return "Пока нет попыток за последние 7 дней. Начни с диагностики — график заполнится реальными ответами.";
            var correct = trend.Sum(point => point.CorrectAttempts);
            return $"За 7 дней сохранено {attempts} попыток, из них {correct} правильных. График обновляется после каждого ответа.";
        }
    }
    public IReadOnlyList<DashboardInsight> Insights => BuildInsights();
    public bool HasInsights => Insights.Count > 0;
    public string InsightsCaption => HasAttemptData
        ? "Рассчитано по сохранённым попыткам, без внешней AI-модели"
        : "Появится после первых сохранённых ответов";
    public string AchievementSummary => Achievements.FirstOrDefault() is { } achievement
        ? $"{achievement.Title} · +{achievement.XpAwarded} XP"
        : "Первое достижение появится после первого сохранённого результата.";
    public string ContinueTopicTitle => Snapshot?.ContinueTopicTitle ?? "Выбери тему после диагностики";
    public string MissionCountText => Snapshot is null ? string.Empty : $"Миссий на сегодня: {Snapshot.TodayMissions.Count}";
    public string WeakTopicCountText => Snapshot is null ? string.Empty : $"Тем для повторения: {Snapshot.WeakTopics.Count}";
    public string NextBossTitle => Snapshot?.NextBoss?.Title ?? "Активный босс не выбран";
    public string NextBossDescription => Snapshot?.NextBoss?.Description ?? "Открой раздел боссов, чтобы посмотреть условия и прогресс.";
    public string NextBossMeta => Snapshot?.NextBoss is { } boss
        ? $"{boss.TaskIds.Count} заданий · {boss.TimeLimitSeconds / 60} мин · награда {boss.XpReward} XP"
        : "Нет активного босса";
    public bool HasMissions => Snapshot is { } snapshot && snapshot.TodayMissions.Count > 0;
    public bool HasWeakTopics => Snapshot is { } weakSnapshot && weakSnapshot.WeakTopics.Count > 0;
    public bool HasUpcomingReviews => Snapshot is { } reviewSnapshot && reviewSnapshot.UpcomingReviews.Count > 0;
    public bool HasRecentExams => Snapshot is { } examSnapshot && examSnapshot.RecentExams.Count > 0;
    public bool HasNextBoss => Snapshot?.NextBoss is not null;

    public AsyncRelayCommand StartCommand { get; }
    public AsyncRelayCommand ContinueCommand { get; }
    public AsyncRelayCommand ZeroCommand { get; }
    public AsyncRelayCommand SubjectsCommand { get; }
    public AsyncRelayCommand AiCommand { get; }
    public AsyncRelayCommand ExamCommand { get; }
    public AsyncRelayCommand ProgressCommand { get; }
    public AsyncRelayCommand OpenPlanCommand { get; }
    public AsyncRelayCommand OpenErrorsCommand { get; }
    public AsyncRelayCommand OpenBossesCommand { get; }
    public AsyncRelayCommand ShopCommand { get; }
    public AsyncRelayCommand RefreshCommand { get; }
    public RelayCommand<SubjectDashboard> OpenSubjectCommand { get; }
    public RelayCommand<string> OpenTopicCommand { get; }

    public override async Task OnNavigatedAsync(object? parameter, CancellationToken cancellationToken = default) =>
        await RunSafeAsync(() => LoadAsync(cancellationToken));

    private async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        Snapshot = await _dashboard.GetAsync(_main.ProfileId, cancellationToken);
        // A launch/open of the dashboard creates today's plan once; missed days are never converted into debt.
        if (Snapshot.TodayMissions.Count == 0)
        {
            await _planner.GetOrCreatePlanAsync(_main.ProfileId, Snapshot.Profile.DailyMinutes, cancellationToken);
            Snapshot = await _dashboard.GetAsync(_main.ProfileId, cancellationToken);
        }
        NotifySnapshotProperties();
    }

    private void NotifySnapshotProperties()
    {
        OnPropertyChanged(nameof(Greeting));
        OnPropertyChanged(nameof(CurrentDate));
        OnPropertyChanged(nameof(ExamCountdown));
        OnPropertyChanged(nameof(LevelText));
        OnPropertyChanged(nameof(CourseProgressValue));
        OnPropertyChanged(nameof(AttemptsValue));
        OnPropertyChanged(nameof(CompletedTasksValue));
        OnPropertyChanged(nameof(CompletedTasksCaption));
        OnPropertyChanged(nameof(StudyTimeValue));
        OnPropertyChanged(nameof(StudyTimeCaption));
        OnPropertyChanged(nameof(Insights));
        OnPropertyChanged(nameof(HasInsights));
        OnPropertyChanged(nameof(InsightsCaption));
        OnPropertyChanged(nameof(StreakValue));
        OnPropertyChanged(nameof(ErrorsValue));
        OnPropertyChanged(nameof(XpValue));
        OnPropertyChanged(nameof(LevelValue));
        OnPropertyChanged(nameof(Achievements));
        OnPropertyChanged(nameof(TopAchievements));
        OnPropertyChanged(nameof(TopMissions));
        OnPropertyChanged(nameof(MissionsOverflowText));
        OnPropertyChanged(nameof(HasMissionOverflow));
        OnPropertyChanged(nameof(AttemptTrend));
        OnPropertyChanged(nameof(HasAchievements));
        OnPropertyChanged(nameof(HasAttemptData));
        OnPropertyChanged(nameof(DailyProgress));
        OnPropertyChanged(nameof(DailyProgressText));
        OnPropertyChanged(nameof(AttemptSummaryText));
        OnPropertyChanged(nameof(FocusInsightText));
        OnPropertyChanged(nameof(AchievementSummary));
        OnPropertyChanged(nameof(ContinueTopicTitle));
        OnPropertyChanged(nameof(MissionCountText));
        OnPropertyChanged(nameof(WeakTopicCountText));
        OnPropertyChanged(nameof(NextBossTitle));
        OnPropertyChanged(nameof(NextBossDescription));
        OnPropertyChanged(nameof(NextBossMeta));
        OnPropertyChanged(nameof(HasMissions));
        OnPropertyChanged(nameof(HasWeakTopics));
        OnPropertyChanged(nameof(HasUpcomingReviews));
        OnPropertyChanged(nameof(HasRecentExams));
        OnPropertyChanged(nameof(HasNextBoss));
    }

    private static string FormatStudyTime(int totalSeconds)
    {
        if (totalSeconds <= 0) return "0 мин";
        var hours = totalSeconds / 3600;
        var minutes = totalSeconds % 3600 / 60;
        return hours > 0 ? $"{hours} ч {minutes:00} м" : $"{Math.Max(1, minutes)} мин";
    }

    private IReadOnlyList<DashboardInsight> BuildInsights()
    {
        if (Snapshot is not { } snapshot) return Array.Empty<DashboardInsight>();
        if (snapshot.TotalAttempts == 0)
        {
            return new[]
            {
                new DashboardInsight("Начни с диагностики",
                    "Пока нет сохранённых попыток. Диагностика определит стартовый уровень, и рекомендации появятся из реального прогресса.")
            };
        }

        var insights = new List<DashboardInsight>();
        var withAttempts = snapshot.Subjects.Where(subject => subject.Attempts > 0).OrderBy(subject => subject.Mastery).ToArray();
        if (withAttempts.FirstOrDefault() is { } weakest)
        {
            insights.Add(new DashboardInsight($"Точка роста · {weakest.Title}",
                $"{weakest.Mastery:P0} освоения по {weakest.Attempts} попыткам. Следующая тема: {weakest.NextTopicTitle}."));
        }
        if (withAttempts.LastOrDefault() is { } strongest && strongest.SubjectId != withAttempts.FirstOrDefault()?.SubjectId)
        {
            insights.Add(new DashboardInsight($"Сильная сторона · {strongest.Title}",
                $"{strongest.Mastery:P0} освоения и {strongest.Attempts} попыток. Закрепи результат практикой формата ЕГЭ."));
        }
        if (snapshot.WeakTopics.Count > 0)
        {
            insights.Add(new DashboardInsight($"Повторение · {snapshot.WeakTopics.Count} тем",
                "Есть темы с освоением ниже 60%. Открой книгу ошибок, чтобы повторить их по реальным ошибкам."));
        }
        if (snapshot.Profile.StreakDays >= 2)
        {
            insights.Add(new DashboardInsight($"Серия · {snapshot.Profile.StreakDays} дн.",
                $"Ежедневная практика по {snapshot.Profile.DailyMinutes} мин удерживает прогресс. Не разрывай серию."));
        }
        return insights.Take(2).ToArray();
    }

    private IReadOnlyList<DashboardTrendPoint> BuildAttemptTrend()
    {
        if (Snapshot is not { } snapshot) return Array.Empty<DashboardTrendPoint>();
        var start = snapshot.CurrentDate.Date.AddDays(-6);
        return Enumerable.Range(0, 7).Select(offset =>
        {
            var date = start.AddDays(offset);
            var attempts = snapshot.RecentAttempts.Where(attempt => attempt.CreatedUtc.Date == date).ToArray();
            return new DashboardTrendPoint(date.ToString("dd.MM"), date, attempts.Length, attempts.Count(attempt => attempt.IsCorrect));
        }).ToArray();
    }

    private async Task StartAsync()
    {
        var topic = Snapshot?.Subjects.FirstOrDefault()?.NextTopicId ?? Snapshot?.ContinueTopicId;
        await _navigation.NavigateAsync("Lesson", topic);
    }
}
