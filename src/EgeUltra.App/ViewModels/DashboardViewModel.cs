using EgeUltra.Adaptive.Planning;
using EgeUltra.Adaptive.Services;
using EgeUltra.App.Services;
using EgeUltra.Core.Models;

namespace EgeUltra.App.ViewModels;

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
    public string CurrentDate => Snapshot?.CurrentDate.ToString("dd MMMM yyyy, dddd") ?? string.Empty;
    public string ExamCountdown => Snapshot is null ? string.Empty : $"До экзамена: {Snapshot.DaysToExam} дн. · цель {Snapshot.Profile.TargetScore}+";
    public string LevelText => Snapshot is null ? string.Empty : $"Уровень {Snapshot.Profile.Level} · {Snapshot.Profile.Xp} XP";
    public string CourseProgressValue => Snapshot is null ? "—" : $"{Snapshot.ReadinessPercent}%";
    public string AttemptsValue => Snapshot is null ? "—" : Snapshot.TotalAttempts.ToString();
    public string StreakValue => Snapshot is null ? "—" : $"{Snapshot.Profile.StreakDays} дн.";
    public string ErrorsValue => Snapshot is null ? "—" : Snapshot.ErrorBookCount.ToString();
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
        OnPropertyChanged(nameof(StreakValue));
        OnPropertyChanged(nameof(ErrorsValue));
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

    private async Task StartAsync()
    {
        var topic = Snapshot?.Subjects.FirstOrDefault()?.NextTopicId ?? Snapshot?.ContinueTopicId;
        await _navigation.NavigateAsync("Lesson", topic);
    }
}
