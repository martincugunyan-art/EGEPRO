using EgeUltra.Adaptive.Planning;
using EgeUltra.App.Services;
using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Models;

namespace EgeUltra.App.ViewModels;

public sealed class DailyPlanViewModel : ViewModelBase
{
    private readonly DailyPlanner _planner;
    private readonly MainViewModel _main;
    private readonly INavigationService _navigation;
    private readonly IUnitOfWork _unitOfWork;
    private DailyPlan? _plan;
    private int _availableMinutes = 60;

    public DailyPlanViewModel(DailyPlanner planner, MainViewModel main, INavigationService navigation, IUnitOfWork unitOfWork)
    {
        _planner = planner; _main = main; _navigation = navigation; _unitOfWork = unitOfWork;
        GenerateCommand = SafeCommand(GenerateAsync);
        RegenerateCommand = SafeCommand(RegenerateAsync);
        StartMissionCommand = new RelayCommand<StudyMission>(mission => _ = RunSafeAsync(() => StartMissionAsync(mission)));
        OpenErrorsCommand = SafeCommand(() => _navigation.NavigateAsync("Errors"));
    }

    public int[] Workloads => DailyPlanner.AllowedWorkloads;
    public int AvailableMinutes { get => _availableMinutes; set => SetProperty(ref _availableMinutes, value); }
    public DailyPlan? Plan { get => _plan; private set => SetProperty(ref _plan, value); }
    public IReadOnlyList<StudyMission> Missions => Plan?.Missions ?? Array.Empty<StudyMission>();
    public AsyncRelayCommand GenerateCommand { get; }
    public AsyncRelayCommand RegenerateCommand { get; }
    public RelayCommand<StudyMission> StartMissionCommand { get; }
    public AsyncRelayCommand OpenErrorsCommand { get; }

    public override async Task OnNavigatedAsync(object? parameter, CancellationToken cancellationToken = default) => await RunSafeAsync(async () =>
    {
        var profile = await _unitOfWork.Repository<UserProfile>().GetByIdAsync(_main.ProfileId, cancellationToken);
        if (profile is not null) AvailableMinutes = profile.DailyMinutes;
        Plan = await _planner.GetOrCreatePlanAsync(_main.ProfileId, AvailableMinutes, cancellationToken);
        OnPropertyChanged(nameof(Missions));
    });

    private async Task GenerateAsync()
    {
        Plan = await _planner.GetOrCreatePlanAsync(_main.ProfileId, AvailableMinutes);
        OnPropertyChanged(nameof(Missions));
        StatusMessage = "План составлен по слабым темам, повторениям и выбранному времени. Пропущенные дни не создают долг.";
    }

    private async Task RegenerateAsync()
    {
        Plan = await _planner.RegenerateAsync(_main.ProfileId, AvailableMinutes);
        OnPropertyChanged(nameof(Missions));
        StatusMessage = "Невыполненные черновые миссии перераспределены без штрафа.";
    }

    private async Task StartMissionAsync(StudyMission? mission)
    {
        if (mission is null) return;
        mission.Status = MissionStatus.InProgress;
        await _unitOfWork.Repository<StudyMission>().UpdateAsync(mission);
        await _unitOfWork.SaveChangesAsync();
        if (string.IsNullOrWhiteSpace(mission.TopicId)) await _navigation.NavigateAsync("Errors");
        else await _navigation.NavigateAsync("Lesson", mission.TopicId);
    }
}
