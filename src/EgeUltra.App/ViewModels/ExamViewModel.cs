using System.Windows.Threading;
using EgeUltra.App.Services;
using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Content;
using EgeUltra.Core.Exams;
using EgeUltra.Core.Models;

namespace EgeUltra.App.ViewModels;

public sealed record ExamQuestionNavItem(string TaskId, int Number, bool IsAnswered, bool IsCurrent)
{
    public string NumberText => Number.ToString("00");
    public string ButtonText => $"{(IsCurrent ? ">" : IsAnswered ? "●" : "○")} {Number:00}";
    public string StatusText => IsCurrent ? "Текущее" : IsAnswered ? "Отвечено" : "Без ответа";
}

public sealed record ExamReviewItem(int Number, ExamQuestionResult Result)
{
    public string NumberText => $"Задание {Number}";
    public bool IsCorrect => Result.IsCorrect;
    public bool NeedsHumanReview => Result.RequiresHumanReview;
}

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
    private int _variantYear;
    private string _answer = string.Empty;
    private string _hint = string.Empty;
    private int _remainingSeconds;
    private int _finishRunning;
    private IReadOnlyList<ImportedExamVariant> _imported = Array.Empty<ImportedExamVariant>();
    private IReadOnlyList<ExamQuestionNavItem> _questionItems = Array.Empty<ExamQuestionNavItem>();

    public ExamViewModel(ExamService exams, IUnitOfWork unitOfWork, MainViewModel main, IClock clock)
    {
        _exams = exams; _unitOfWork = unitOfWork; _main = main; _clock = clock;
        _variantYear = clock.UtcNow.Year;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += OnTick;
        StartCommand = SafeCommand(StartAsync, () => Session is null);
        StartImportedCommand = new RelayCommand<ImportedExamVariant>(variant => _ = RunSafeAsync(() => StartImportedAsync(variant)), variant => variant is not null && Session is null);
        NextCommand = SafeCommand(NextAsync, () => HasActiveSession && Session!.CurrentIndex < Questions.Count - 1);
        PreviousCommand = SafeCommand(PreviousAsync, () => HasActiveSession && Session!.CurrentIndex > 0);
        SaveCommand = SafeCommand(SaveCurrentAsync, () => HasActiveSession);
        FinishCommand = SafeCommand(FinishAsync, () => HasActiveSession && Volatile.Read(ref _finishRunning) == 0);
        SelectQuestionCommand = new RelayCommand<ExamQuestionNavItem>(item => _ = RunSafeAsync(() => SelectQuestionAsync(item)), item => item is not null && HasActiveSession);
        HintCommand = new RelayCommand(() => Hint = CurrentTask?.Hint ?? string.Empty, () => HasActiveSession && !string.IsNullOrWhiteSpace(CurrentTask?.Hint));
        PickChoiceCommand = new RelayCommand<string>(choice => { if (!string.IsNullOrWhiteSpace(choice)) Answer = choice; }, _ => HasActiveSession);
        ResetCommand = new RelayCommand(Reset, () => Session?.IsCompleted == true);
    }

    public IReadOnlyList<SubjectId> Subjects => Enum.GetValues<SubjectId>();
    public SubjectId SelectedSubject { get => _selectedSubject; set => SetProperty(ref _selectedSubject, value); }
    public int VariantNumber { get => _variantNumber; set => SetProperty(ref _variantNumber, Math.Max(1, value)); }
    public int VariantYear { get => _variantYear; set => SetProperty(ref _variantYear, Math.Clamp(value, 2000, 2100)); }
    public ExamSession? Session { get => _session; private set => SetProperty(ref _session, value); }
    public ExamCompletionResult? Result { get => _result; private set => SetProperty(ref _result, value); }
    public IReadOnlyList<ImportedExamVariant> Imported { get => _imported; private set { if (SetProperty(ref _imported, value)) OnPropertyChanged(nameof(HasImported)); } }
    public bool HasImported => Imported.Count > 0;
    public IReadOnlyList<LearningTask> Questions => Session?.Variant.Tasks ?? Array.Empty<LearningTask>();
    public IReadOnlyList<ExamQuestionNavItem> QuestionItems { get => _questionItems; private set => SetProperty(ref _questionItems, value); }
    public LearningTask? CurrentTask => Session?.CurrentTask;
    public bool HasActiveSession => Session is { IsCompleted: false };
    public bool ShowSetup => Session is null;
    public int AnsweredCount => Session?.Answers.Values.Count(value => !string.IsNullOrWhiteSpace(value)) ?? 0;
    public string Answer { get => _answer; set => SetProperty(ref _answer, value); }
    public int RemainingSeconds { get => _remainingSeconds; private set { if (SetProperty(ref _remainingSeconds, value)) OnPropertyChanged(nameof(TimerText)); } }
    public string TimerText => $"{RemainingSeconds / 60:00}:{RemainingSeconds % 60:00}";
    public string ProgressText => Session is null ? "Вариант не начат" : Session.IsCompleted
        ? $"Вариант завершён · отвечено {AnsweredCount} из {Questions.Count}"
        : $"Задание {Session.CurrentIndex + 1} из {Questions.Count} · отвечено {AnsweredCount}";
    public string MaterialWarning => Session is null ? string.Empty : Session.Variant.IsOfficial
        ? "Материал помечен как официальный при импорте; проверь источник и год."
        : "Авторский тренировочный вариант — не официальная демоверсия ФИПИ.";
    public string PrimaryScoreText => Result is null ? string.Empty : $"{Result.PrimaryScore} / {Result.MaxPrimaryScore}";
    public string TestScoreText => Result?.TestScore?.ToString() ?? (Result is null ? string.Empty : "Нет официальной таблицы");
    public string ResultAnsweredText => Result is null ? string.Empty : $"Отвечено: {Result.AnsweredCount} из {Result.TotalCount}";
    public string ResultAnsweredValue => Result is null ? string.Empty : $"{Result.AnsweredCount} / {Result.TotalCount}";
    public AsyncRelayCommand StartCommand { get; }
    public RelayCommand<ImportedExamVariant> StartImportedCommand { get; }
    public AsyncRelayCommand NextCommand { get; }
    public AsyncRelayCommand PreviousCommand { get; }
    public AsyncRelayCommand SaveCommand { get; }
    public AsyncRelayCommand FinishCommand { get; }
    public RelayCommand<ExamQuestionNavItem> SelectQuestionCommand { get; }
    public RelayCommand ResetCommand { get; }
    public RelayCommand HintCommand { get; }
    public RelayCommand<string> PickChoiceCommand { get; }
    public string Hint { get => _hint; private set { if (SetProperty(ref _hint, value)) OnPropertyChanged(nameof(HasHint)); } }
    public bool HasHint => !string.IsNullOrWhiteSpace(Hint);
    public bool HasChoices => CurrentTask is { Choices.Count: > 0 };
    public string QuestionNumberText => CurrentTask is null ? string.Empty : $"Задание {Session!.CurrentIndex + 1} из {Questions.Count}";
    public string CurrentDifficultyText => CurrentTask?.Difficulty switch
    {
        Difficulty.Foundation => "Фундамент",
        Difficulty.Basic => "Базовый",
        Difficulty.Intermediate => "Средний",
        Difficulty.Advanced => "Повышенный",
        Difficulty.Exam => "Экзаменационный",
        _ => string.Empty
    };
    public string QuestionPointsText => CurrentTask is null ? string.Empty : $"Балл: {CurrentTask.ScoreWeight}";
    public string TaskCountText => Questions.Count == 0 ? string.Empty : $"{AnsweredCount} из {Questions.Count} отвечено";
    public string ResultCorrectText => Result is null ? string.Empty : $"Верно: {Result.Questions.Count(item => item.IsCorrect)} из {Result.TotalCount}";
    public string ResultPendingText
    {
        get
        {
            if (Result is null) return string.Empty;
            var pending = Result.Questions.Count(item => item.RequiresHumanReview);
            return pending == 0 ? string.Empty : $"Ждут эксперта: {pending}";
        }
    }
    public IReadOnlyList<ExamReviewItem> ReviewItems => Result is null
        ? Array.Empty<ExamReviewItem>()
        : Result.Questions.Select((item, index) => new ExamReviewItem(index + 1, item)).ToArray();

    public override async Task OnNavigatedAsync(object? parameter, CancellationToken cancellationToken = default) => await RunSafeAsync(async () =>
    {
        Imported = (await _unitOfWork.Repository<ImportedExamVariant>().GetAllAsync(cancellationToken)).Where(item => item.ProfileId == _main.ProfileId).ToArray();
        if (Session is null && _main.Profile is not null) VariantYear = _main.Profile.MaterialYear;
        if (Session is null && parameter is ExamSession { IsCompleted: false } resume) AttachSession(resume);
    });

    internal async Task StartAsync()
    {
        if (Session is not null) return;
        var variant = _exams.CreateTrainingVariant(SelectedSubject, VariantYear, VariantNumber);
        AttachSession(await _exams.StartAsync(_main.ProfileId, variant));
    }

    internal async Task StartImportedAsync(ImportedExamVariant? imported)
    {
        if (imported is null || Session is not null) return;
        AttachSession(await _exams.StartImportedAsync(_main.ProfileId, imported.VariantKey));
    }

    internal async Task NextAsync()
    {
        if (!HasActiveSession) return;
        await SaveCurrentAsync();
        if (Session!.CurrentIndex < Questions.Count - 1) Session.CurrentIndex++;
        Answer = GetAnswer(); Hint = string.Empty; RaiseSessionProperties();
    }

    internal async Task PreviousAsync()
    {
        if (!HasActiveSession) return;
        await SaveCurrentAsync();
        if (Session!.CurrentIndex > 0) Session.CurrentIndex--;
        Answer = GetAnswer(); Hint = string.Empty; RaiseSessionProperties();
    }

    internal async Task SelectQuestionAsync(ExamQuestionNavItem? item)
    {
        if (!HasActiveSession || item is null) return;
        var index = Questions.ToList().FindIndex(task => task.Id == item.TaskId);
        if (index < 0) return;
        await SaveCurrentAsync();
        Session!.CurrentIndex = index; Answer = GetAnswer(); Hint = string.Empty; RaiseSessionProperties();
    }

    internal async Task SaveCurrentAsync()
    {
        if (Session?.CurrentTask is null) return;
        await _exams.SaveAnswerAsync(Session, Session.CurrentTask.Id, Answer);
        RaiseSessionProperties();
    }

    internal async Task FinishAsync()
    {
        var session = Session;
        if (session is null || session.IsCompleted || Interlocked.CompareExchange(ref _finishRunning, 1, 0) != 0) return;
        _timer.Stop();
        try
        {
            await SaveCurrentAsync();
            var result = await _exams.FinishAsync(session);
            if (!ReferenceEquals(Session, session)) return;
            Result = result;
            RemainingSeconds = session.RemainingSeconds(_clock.UtcNow);
            StatusMessage = result.Warning;
            RaiseSessionProperties();
            await _main.RefreshProfileAsync();
        }
        finally
        {
            Interlocked.Exchange(ref _finishRunning, 0);
            if (ReferenceEquals(Session, session) && !session.IsCompleted) _timer.Start();
        }
    }

    private void OnTick(object? sender, EventArgs args) => _ = TickAsync();

    internal async Task TickAsync()
    {
        var session = Session;
        if (session is null || session.IsCompleted) { _timer.Stop(); return; }
        RemainingSeconds = session.RemainingSeconds(_clock.UtcNow);
        if (RemainingSeconds > 0) return;
        // Keep the timer alive when another command holds RunSafeAsync's busy gate.
        // FinishAsync stops it as soon as completion actually starts; otherwise the next tick retries.
        await RunSafeAsync(FinishAsync);
    }

    private void AttachSession(ExamSession session)
    {
        Interlocked.Exchange(ref _finishRunning, 0);
        Session = session;
        Result = null; Answer = GetAnswer(); Hint = string.Empty; RemainingSeconds = session.RemainingSeconds(_clock.UtcNow);
        StatusMessage = string.Empty;
        if (session.IsCompleted) _timer.Stop(); else _timer.Start();
        RaiseSessionProperties();
    }

    private void Reset()
    {
        _timer.Stop();
        Interlocked.Exchange(ref _finishRunning, 0);
        Session = null; Result = null; Answer = string.Empty; Hint = string.Empty; RemainingSeconds = 0;
        StatusMessage = string.Empty;
        RaiseSessionProperties();
    }

    private string GetAnswer() => Session is not null && CurrentTask is not null && Session.Answers.TryGetValue(CurrentTask.Id, out var answer) ? answer : string.Empty;

    private void RaiseSessionProperties()
    {
        QuestionItems = Questions.Select((task, index) => new ExamQuestionNavItem(task.Id, index + 1,
            Session!.Answers.TryGetValue(task.Id, out var answer) && !string.IsNullOrWhiteSpace(answer),
            HasActiveSession && Session.CurrentIndex == index)).ToArray();
        OnPropertyChanged(nameof(CurrentTask)); OnPropertyChanged(nameof(Questions)); OnPropertyChanged(nameof(ProgressText));
        OnPropertyChanged(nameof(MaterialWarning)); OnPropertyChanged(nameof(HasActiveSession)); OnPropertyChanged(nameof(ShowSetup));
        OnPropertyChanged(nameof(AnsweredCount)); OnPropertyChanged(nameof(PrimaryScoreText)); OnPropertyChanged(nameof(TestScoreText));
        OnPropertyChanged(nameof(ResultAnsweredText)); OnPropertyChanged(nameof(ResultAnsweredValue));
        OnPropertyChanged(nameof(ResultCorrectText));
        OnPropertyChanged(nameof(ResultPendingText)); OnPropertyChanged(nameof(ReviewItems));
        OnPropertyChanged(nameof(QuestionNumberText)); OnPropertyChanged(nameof(CurrentDifficultyText));
        OnPropertyChanged(nameof(QuestionPointsText)); OnPropertyChanged(nameof(HasChoices));
        OnPropertyChanged(nameof(TaskCountText));
        StartCommand.RaiseCanExecuteChanged(); StartImportedCommand.RaiseCanExecuteChanged();
        NextCommand.RaiseCanExecuteChanged(); PreviousCommand.RaiseCanExecuteChanged(); SaveCommand.RaiseCanExecuteChanged();
        FinishCommand.RaiseCanExecuteChanged(); SelectQuestionCommand.RaiseCanExecuteChanged(); ResetCommand.RaiseCanExecuteChanged();
        HintCommand.RaiseCanExecuteChanged(); PickChoiceCommand.RaiseCanExecuteChanged();
    }

    public void Dispose()
    {
        _timer.Stop();
        _timer.Tick -= OnTick;
    }
}
