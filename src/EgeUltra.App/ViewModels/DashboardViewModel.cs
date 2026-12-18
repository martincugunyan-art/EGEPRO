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
        RefreshCommand = SafeCommand(() => LoadAsync());
        OpenSubjectCommand = new RelayCommand<SubjectDashboard>(subject => { if (subject is not null) _ = _navigation.NavigateAsync("Skills", subject.SubjectId); });
        OpenTopicCommand = new RelayCommand<string>(topic => { if (!string.IsNullOrEmpty(topic)) _ = _navigation.NavigateAsync("Lesson", topic); });
    }

    public DashboardSnapshot? Snapshot { get => _snapshot; private set => SetProperty(ref _snapshot, value); }
    public string Greeting => $"Привет, {Snapshot?.Profile.DisplayName ?? "Ученик"}!";
    public string CurrentDate => Snapshot?.CurrentDate.ToString("dd MMMM yyyy, dddd") ?? string.Empty;
    public string ExamCountdown => Snapshot is null ? string.Empty : $"До экзамена: {Snapshot.DaysToExam} дн. · цель {Snapshot.Profile.TargetScore}+";
    public string LevelText => Snapshot is null ? string.Empty : $"Уровень {Snapshot.Profile.Level} · {Snapshot.Profile.Xp} XP";
    public AsyncRelayCommand StartCommand { get; }
    public AsyncRelayCommand ContinueCommand { get; }
    public AsyncRelayCommand ZeroCommand { get; }
    public AsyncRelayCommand SubjectsCommand { get; }
    public AsyncRelayCommand AiCommand { get; }
    public AsyncRelayCommand ExamCommand { get; }
    public AsyncRelayCommand ProgressCommand { get; }
    public AsyncRelayCommand RefreshCommand { get; }
    public RelayCommand<SubjectDashboard> OpenSubjectCommand { get; }
    public RelayCommand<string> OpenTopicCommand { get; }

    public override async Task OnNavigatedAsync(object? parameter, CancellationToken cancellationToken = default) => await RunSafeAsync(() => LoadAsync(cancellationToken));

    private async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        Snapshot = await _dashboard.GetAsync(_main.ProfileId, cancellationToken);
        // A launch/open of the dashboard creates today's plan once; missed days are never converted into debt.
        if (Snapshot.TodayMissions.Count == 0)
        {
            await _planner.GetOrCreatePlanAsync(_main.ProfileId, Snapshot.Profile.DailyMinutes, cancellationToken);
            Snapshot = await _dashboard.GetAsync(_main.ProfileId, cancellationToken);
        }
        OnPropertyChanged(nameof(Greeting)); OnPropertyChanged(nameof(CurrentDate)); OnPropertyChanged(nameof(ExamCountdown)); OnPropertyChanged(nameof(LevelText));
    }

    private async Task StartAsync()
    {
        var topic = Snapshot?.Subjects.FirstOrDefault()?.NextTopicId ?? Snapshot?.ContinueTopicId;
        await _navigation.NavigateAsync("Lesson", topic);
    }
}
