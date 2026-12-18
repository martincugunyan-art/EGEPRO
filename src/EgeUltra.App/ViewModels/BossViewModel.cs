using System.Windows.Threading;
using EgeUltra.Adaptive.Services;
using EgeUltra.App.Services;
using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Content;
using EgeUltra.Core.Models;

namespace EgeUltra.App.ViewModels;

public sealed class BossViewModel : ViewModelBase, IDisposable
{
    private readonly IContentCatalog _catalog;
    private readonly BossEngine _engine;
    private readonly MainViewModel _main;
    private readonly IClock _clock;
    private readonly DispatcherTimer _timer;
    private BossSession? _session;
    private BossDefinition? _selectedBoss;
    private BossSubmissionResult? _result;
    private string _answer = string.Empty;
    private string _feedback = string.Empty;
    private int _remainingSeconds;

    public BossViewModel(IContentCatalog catalog, BossEngine engine, MainViewModel main, IClock clock)
    {
        _catalog = catalog; _engine = engine; _main = main; _clock = clock;
        Bosses = catalog.Subjects.SelectMany(subject => subject.Bosses).ToArray();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += OnTick;
        SelectBossCommand = new RelayCommand<BossDefinition>(boss => SelectedBoss = boss);
        StartCommand = SafeCommand(StartAsync, () => SelectedBoss is not null && (_session is null || _session.IsCompleted));
        SubmitCommand = SafeCommand(SubmitAsync, () => _session?.CurrentTask is not null);
        FinishCommand = SafeCommand(() => FinishAsync(false), () => _session is not null);
    }

    public IReadOnlyList<BossDefinition> Bosses { get; }
    public BossDefinition? SelectedBoss { get => _selectedBoss; set { if (SetProperty(ref _selectedBoss, value)) StartCommand.RaiseCanExecuteChanged(); } }
    public BossSession? Session { get => _session; private set => SetProperty(ref _session, value); }
    public BossSubmissionResult? Result { get => _result; private set => SetProperty(ref _result, value); }
    public LearningTask? CurrentTask => Session?.CurrentTask;
    public string Answer { get => _answer; set => SetProperty(ref _answer, value); }
    public string Feedback { get => _feedback; private set => SetProperty(ref _feedback, value); }
    public int RemainingSeconds { get => _remainingSeconds; private set => SetProperty(ref _remainingSeconds, value); }
    public string TimerText => $"{RemainingSeconds / 60:00}:{RemainingSeconds % 60:00}";
    public string ScoreText => Session is null ? "Битва не начата" : $"Урон: {Session.Score}/{Session.Tasks.Count} · попытки: {Session.AttemptsUsed}";
    public double BossHealth => Session is null ? 100 : Math.Clamp(100 - Session.Score * 100.0 / Math.Max(1, Session.Tasks.Count), 0, 100);
    public RelayCommand<BossDefinition> SelectBossCommand { get; }
    public AsyncRelayCommand StartCommand { get; }
    public AsyncRelayCommand SubmitCommand { get; }
    public AsyncRelayCommand FinishCommand { get; }

    public override Task OnNavigatedAsync(object? parameter, CancellationToken cancellationToken = default)
    {
        SelectedBoss ??= Bosses.FirstOrDefault();
        return Task.CompletedTask;
    }

    private async Task StartAsync()
    {
        if (SelectedBoss is null) return;
        Session = _engine.Start(_main.ProfileId, SelectedBoss.Id);
        Result = null; Answer = string.Empty; Feedback = "Босс активен. Отвечай по шагам; ошибка не блокирует обучение.";
        RemainingSeconds = Session.RemainingSeconds(_clock.UtcNow);
        _timer.Start();
        RaiseSessionProperties();
        await Task.CompletedTask;
    }

    private async Task SubmitAsync()
    {
        if (Session?.CurrentTask is null) return;
        var result = await _engine.SubmitAsync(Session, Answer, 30);
        Result = result; Feedback = result.Message + "\n" + result.Grade.Feedback + $"\nXP: +{result.AwardedXp}. Монеты: +{result.AwardedCoins}.";
        Answer = string.Empty; RemainingSeconds = result.RemainingSeconds;
        if (result.IsCompleted) _timer.Stop();
        RaiseSessionProperties();
        await _main.RefreshProfileAsync();
    }

    private async Task FinishAsync(bool timedOut)
    {
        if (Session is null) return;
        _timer.Stop();
        var result = await _engine.FinishAsync(Session, timedOut);
        Result = result; Feedback = result.Message + $"\nXP: +{result.AwardedXp}. Монеты: +{result.AwardedCoins}."; RemainingSeconds = result.RemainingSeconds;
        RaiseSessionProperties();
        await _main.RefreshProfileAsync();
    }

    private async void OnTick(object? sender, EventArgs args)
    {
        if (Session is null || Session.IsCompleted) { _timer.Stop(); return; }
        RemainingSeconds = Session.RemainingSeconds(_clock.UtcNow);
        if (RemainingSeconds > 0) return;
        _timer.Stop();
        await RunSafeAsync(() => FinishAsync(true));
    }

    private void RaiseSessionProperties()
    {
        OnPropertyChanged(nameof(CurrentTask)); OnPropertyChanged(nameof(ScoreText)); OnPropertyChanged(nameof(BossHealth)); OnPropertyChanged(nameof(TimerText));
        SubmitCommand.RaiseCanExecuteChanged(); FinishCommand.RaiseCanExecuteChanged(); StartCommand.RaiseCanExecuteChanged();
    }

    public void Dispose() => _timer.Stop();
}
