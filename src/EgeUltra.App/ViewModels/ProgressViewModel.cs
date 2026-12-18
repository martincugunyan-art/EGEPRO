using EgeUltra.App.Services;
using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Exams;
using EgeUltra.Core.Models;

namespace EgeUltra.App.ViewModels;

public sealed class ProgressViewModel : ViewModelBase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ScorePredictor _predictor;
    private readonly MainViewModel _main;
    private readonly INavigationService _navigation;
    private IReadOnlyList<SubjectForecast> _forecasts = Array.Empty<SubjectForecast>();
    private IReadOnlyList<ExamAttempt> _exams = Array.Empty<ExamAttempt>();
    private IReadOnlyList<TopicProgress> _progress = Array.Empty<TopicProgress>();
    private IReadOnlyList<Achievement> _achievements = Array.Empty<Achievement>();
    private IReadOnlyList<(DateTime Date, int Score)> _scoreHistory = Array.Empty<(DateTime Date, int Score)>();

    public ProgressViewModel(IUnitOfWork unitOfWork, ScorePredictor predictor, MainViewModel main, INavigationService navigation)
    {
        _unitOfWork = unitOfWork; _predictor = predictor; _main = main; _navigation = navigation;
        RefreshCommand = SafeCommand(() => LoadAsync());
        OpenSettingsCommand = SafeCommand(() => _navigation.NavigateAsync("Settings"));
    }

    public IReadOnlyList<SubjectForecast> Forecasts { get => _forecasts; private set => SetProperty(ref _forecasts, value); }
    public IReadOnlyList<ExamAttempt> Exams { get => _exams; private set => SetProperty(ref _exams, value); }
    public IReadOnlyList<TopicProgress> ProgressItems { get => _progress; private set => SetProperty(ref _progress, value); }
    public IReadOnlyList<Achievement> Achievements { get => _achievements; private set => SetProperty(ref _achievements, value); }
    public IReadOnlyList<(DateTime Date, int Score)> ScoreHistory { get => _scoreHistory; private set => SetProperty(ref _scoreHistory, value); }
    public int TotalAttempts { get; private set; }
    public double CorrectRate { get; private set; }
    public double OverallMastery { get; private set; }
    public string LevelText { get; private set; } = string.Empty;
    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand OpenSettingsCommand { get; }

    public override async Task OnNavigatedAsync(object? parameter, CancellationToken cancellationToken = default) => await RunSafeAsync(() => LoadAsync(cancellationToken));

    private async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        var attempts = (await _unitOfWork.Repository<TaskAttempt>().GetAllAsync(cancellationToken)).Where(item => item.ProfileId == _main.ProfileId).ToArray();
        TotalAttempts = attempts.Length;
        CorrectRate = attempts.Length == 0 ? 0 : attempts.Average(item => item.IsCorrect ? 1 : 0);
        ProgressItems = (await _unitOfWork.Repository<TopicProgress>().GetAllAsync(cancellationToken)).Where(item => item.ProfileId == _main.ProfileId).ToArray();
        OverallMastery = ProgressItems.Count == 0 ? 0 : ProgressItems.Average(item => item.Mastery);
        Exams = (await _unitOfWork.Repository<ExamAttempt>().GetAllAsync(cancellationToken)).Where(item => item.ProfileId == _main.ProfileId && item.CompletedUtc.HasValue).OrderByDescending(item => item.CompletedUtc).ToArray();
        Achievements = (await _unitOfWork.Repository<Achievement>().GetAllAsync(cancellationToken)).Where(item => item.ProfileId == _main.ProfileId).OrderByDescending(item => item.UnlockedUtc).ToArray();
        Forecasts = await _predictor.PredictAsync(_main.ProfileId, cancellationToken);
        ScoreHistory = Exams.Where(item => item.TestScore.HasValue).OrderBy(item => item.CompletedUtc).Select(item => (item.CompletedUtc!.Value, item.TestScore!.Value)).ToArray();
        var profile = await _unitOfWork.Repository<UserProfile>().GetByIdAsync(_main.ProfileId, cancellationToken);
        LevelText = profile is null ? string.Empty : $"Уровень {profile.Level} · {profile.Xp} XP · серия {profile.StreakDays} дн.";
        OnPropertyChanged(nameof(TotalAttempts)); OnPropertyChanged(nameof(CorrectRate)); OnPropertyChanged(nameof(OverallMastery)); OnPropertyChanged(nameof(LevelText));
    }
}
