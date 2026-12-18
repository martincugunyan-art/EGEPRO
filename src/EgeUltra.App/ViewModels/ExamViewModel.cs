using System.Windows.Threading;
using EgeUltra.App.Services;
using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Content;
using EgeUltra.Core.Exams;
using EgeUltra.Core.Models;

namespace EgeUltra.App.ViewModels;

public sealed class ExamViewModel : ViewModelBase, IDisposable
{
    private readonly ExamService _exams;
    private readonly IUnitOfWork _unitOfWork;
    private readonly MainViewModel _main;
    private readonly IClock _clock;
    private readonly DispatcherTimer _timer;
    private ExamSession? _session;
    private ExamCompletionResult? _result;
    private SubjectId _selectedSubject = SubjectId.Mathematics;
    private int _variantNumber = 1;
    private string _answer = string.Empty;
    private int _remainingSeconds;
    private IReadOnlyList<ImportedExamVariant> _imported = Array.Empty<ImportedExamVariant>();

    public ExamViewModel(ExamService exams, IUnitOfWork unitOfWork, MainViewModel main, IClock clock)
    {
        _exams = exams; _unitOfWork = unitOfWork; _main = main; _clock = clock;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += OnTick;
        StartCommand = SafeCommand(StartAsync);
        StartImportedCommand = new RelayCommand<ImportedExamVariant>(variant => _ = RunSafeAsync(() => StartImportedAsync(variant)));
        NextCommand = SafeCommand(NextAsync);
        PreviousCommand = SafeCommand(PreviousAsync);
        SaveCommand = SafeCommand(SaveCurrentAsync);
        FinishCommand = SafeCommand(FinishAsync);
        SelectQuestionCommand = new RelayCommand<LearningTask>(task => _ = RunSafeAsync(() => SelectQuestionAsync(task)));
    }

    public IReadOnlyList<SubjectId> Subjects => Enum.GetValues<SubjectId>();
    public SubjectId SelectedSubject { get => _selectedSubject; set => SetProperty(ref _selectedSubject, value); }
    public int VariantNumber { get => _variantNumber; set => SetProperty(ref _variantNumber, Math.Max(1, value)); }
    public ExamSession? Session { get => _session; private set => SetProperty(ref _session, value); }
    public ExamCompletionResult? Result { get => _result; private set => SetProperty(ref _result, value); }
    public IReadOnlyList<ImportedExamVariant> Imported { get => _imported; private set => SetProperty(ref _imported, value); }
    public IReadOnlyList<LearningTask> Questions => Session?.Variant.Tasks ?? Array.Empty<LearningTask>();
    public LearningTask? CurrentTask => Session?.CurrentTask;
    public string Answer { get => _answer; set => SetProperty(ref _answer, value); }
    public int RemainingSeconds { get => _remainingSeconds; private set => SetProperty(ref _remainingSeconds, value); }
    public string TimerText => $"{RemainingSeconds / 60:00}:{RemainingSeconds % 60:00}";
    public string ProgressText => Session is null ? "Вариант не начат" : $"Задание {Session.CurrentIndex + 1} из {Questions.Count} · отвечено {Session.Answers.Values.Count(value => !string.IsNullOrWhiteSpace(value))}";
    public string MaterialWarning => Session?.Variant.IsOfficial == true ? "Материал помечен как официальный при импорте; проверь источник и год." : "Авторский тренировочный вариант — не официальная демоверсия ФИПИ.";
    public AsyncRelayCommand StartCommand { get; }
    public RelayCommand<ImportedExamVariant> StartImportedCommand { get; }
    public AsyncRelayCommand NextCommand { get; }
    public AsyncRelayCommand PreviousCommand { get; }
    public AsyncRelayCommand SaveCommand { get; }
    public AsyncRelayCommand FinishCommand { get; }
    public RelayCommand<LearningTask> SelectQuestionCommand { get; }

    public override async Task OnNavigatedAsync(object? parameter, CancellationToken cancellationToken = default) => await RunSafeAsync(async () =>
    {
        Imported = (await _unitOfWork.Repository<ImportedExamVariant>().GetAllAsync(cancellationToken)).Where(item => item.ProfileId == _main.ProfileId).ToArray();
    });

    private async Task StartAsync()
    {
        var variant = _exams.CreateTrainingVariant(SelectedSubject, DateTime.UtcNow.Year, VariantNumber);
        Session = await _exams.StartAsync(_main.ProfileId, variant);
        Result = null; Answer = string.Empty; RemainingSeconds = Session.RemainingSeconds(_clock.UtcNow);
        _timer.Start(); RaiseSessionProperties();
    }

    private async Task StartImportedAsync(ImportedExamVariant? imported)
    {
        if (imported is null) return;
        Session = await _exams.StartImportedAsync(_main.ProfileId, imported.VariantKey);
        Result = null; Answer = string.Empty; RemainingSeconds = Session.RemainingSeconds(_clock.UtcNow);
        _timer.Start(); RaiseSessionProperties();
    }

    private async Task NextAsync()
    {
        if (Session is null) return;
        await SaveCurrentAsync();
        if (Session.CurrentIndex < Questions.Count - 1) Session.CurrentIndex++;
        Answer = GetAnswer(); RaiseSessionProperties();
    }

    private async Task PreviousAsync()
    {
        if (Session is null) return;
        await SaveCurrentAsync();
        if (Session.CurrentIndex > 0) Session.CurrentIndex--;
        Answer = GetAnswer(); RaiseSessionProperties();
    }

    private async Task SelectQuestionAsync(LearningTask? task)
    {
        if (Session is null || task is null) return;
        var index = Questions.ToList().FindIndex(item => item.Id == task.Id);
        if (index < 0) return;
        await SaveCurrentAsync();
        Session.CurrentIndex = index; Answer = GetAnswer(); RaiseSessionProperties();
    }

    private async Task SaveCurrentAsync()
    {
        if (Session?.CurrentTask is null) return;
        await _exams.SaveAnswerAsync(Session, Session.CurrentTask.Id, Answer);
        RaiseSessionProperties();
    }

    private async Task FinishAsync()
    {
        if (Session is null) return;
        await SaveCurrentAsync();
        _timer.Stop();
        Result = await _exams.FinishAsync(Session);
        RemainingSeconds = Session.RemainingSeconds(_clock.UtcNow);
        StatusMessage = Result.Warning;
        RaiseSessionProperties();
        await _main.RefreshProfileAsync();
    }

    private async void OnTick(object? sender, EventArgs args)
    {
        if (Session is null || Session.IsCompleted) { _timer.Stop(); return; }
        RemainingSeconds = Session.RemainingSeconds(_clock.UtcNow);
        if (RemainingSeconds > 0) return;
        _timer.Stop();
        await RunSafeAsync(FinishAsync);
    }

    private string GetAnswer() => Session is not null && CurrentTask is not null && Session.Answers.TryGetValue(CurrentTask.Id, out var answer) ? answer : string.Empty;
    private void RaiseSessionProperties()
    {
        OnPropertyChanged(nameof(CurrentTask)); OnPropertyChanged(nameof(Questions)); OnPropertyChanged(nameof(ProgressText)); OnPropertyChanged(nameof(MaterialWarning)); OnPropertyChanged(nameof(TimerText));
    }

    public void Dispose() => _timer.Stop();
}
