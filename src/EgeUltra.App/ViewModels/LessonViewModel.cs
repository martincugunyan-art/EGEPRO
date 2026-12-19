using System.Diagnostics;
using EgeUltra.Adaptive.Services;
using EgeUltra.App.Services;
using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Content;
using EgeUltra.Core.Learning;
using EgeUltra.Core.Models;

namespace EgeUltra.App.ViewModels;

public sealed class LessonViewModel : ViewModelBase
{
    private readonly IContentCatalog _catalog;
    private readonly SuperExplainer _explainer;
    private readonly LearningOrchestrator _orchestrator;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TopicAccessService _access;
    private readonly MainViewModel _main;
    private readonly INavigationService _navigation;
    private readonly Stopwatch _stopwatch = new();
    private readonly HashSet<string> _solvedTasks = new(StringComparer.Ordinal);
    private string _topicId = string.Empty;
    private LearningTopic? _topic;
    private LearningTask? _currentTask;
    private ExplanationContent? _explanation;
    private IReadOnlyList<TopicAccessItem> _topicItems = Array.Empty<TopicAccessItem>();
    private SubjectId _selectedSubject = SubjectId.Mathematics;
    private string _answer = string.Empty;
    private string _feedback = string.Empty;
    private string _hint = string.Empty;
    private int _hintsUsed;
    private int _revision;
    private bool _teachUntilSolved = true;
    private bool _mainProgramOnly = true;

    public LessonViewModel(
        IContentCatalog catalog,
        SuperExplainer explainer,
        LearningOrchestrator orchestrator,
        IUnitOfWork unitOfWork,
        TopicAccessService access,
        MainViewModel main,
        INavigationService navigation)
    {
        _catalog = catalog; _explainer = explainer; _orchestrator = orchestrator;
        _unitOfWork = unitOfWork; _access = access; _main = main; _navigation = navigation;
        Subjects = catalog.Subjects;
        SelectSubjectCommand = new RelayCommand<SubjectId>(subject => _ = RunSafeAsync(() => SelectSubjectAsync(subject)));
        SelectTopicCommand = new RelayCommand<TopicAccessItem>(item => _ = RunSafeAsync(() => SelectTopicAsync(item?.Topic)));
        ExplainCommand = new RelayCommand<ExplanationStyle>(style => Explain(style));
        NotUnderstoodCommand = new RelayCommand(() => ExplainDifferently());
        SimplerCommand = new RelayCommand(ExplainSimpler);
        DifferentCommand = new RelayCommand(() => ExplainDifferently());
        ExampleCommand = new RelayCommand(() => Explain(ExplanationStyle.Examples));
        StepsCommand = new RelayCommand(() => Explain(ExplanationStyle.StepByStep));
        WhyCommand = new RelayCommand(() => Explain(ExplanationStyle.WhyItWorks));
        PracticeCommand = new RelayCommand(() => Explain(ExplanationStyle.Practice));
        HintCommand = new RelayCommand(ShowHint);
        SubmitCommand = SafeCommand(SubmitAsync);
        NextTaskCommand = new RelayCommand(() => _ = RunSafeAsync(NextTaskAsync));
        SimilarTaskCommand = new RelayCommand(() => _ = RunSafeAsync(SimilarTaskAsync));
        CheckUnderstandingCommand = new RelayCommand(CheckUnderstanding);
        ToggleTeachModeCommand = new RelayCommand(() =>
        {
            TeachUntilSolved = !TeachUntilSolved;
            StatusMessage = TeachUntilSolved
                ? "Режим включён: нерешённое задание нельзя пропустить кнопкой «Следующее» или «Похожее задание»."
                : "Свободная практика: можно перейти к другому заданию.";
        });
        ToggleProgramModeCommand = new RelayCommand(() => _ = RunSafeAsync(ToggleProgramModeAsync));
        PickChoiceCommand = new RelayCommand<string>(choice =>
        {
            if (!string.IsNullOrWhiteSpace(choice)) Answer = choice;
        });
        OpenErrorsCommand = SafeCommand(() => _navigation.NavigateAsync("Errors"));
    }

    public IReadOnlyList<ISubjectCatalog> Subjects { get; }
    public IReadOnlyList<LearningTopic> Topics => _catalog.GetTopics(SelectedSubject);
    public IReadOnlyList<TopicAccessItem> TopicItems { get => _topicItems; private set => SetProperty(ref _topicItems, value); }
    public SubjectId SelectedSubject
    {
        get => _selectedSubject;
        private set
        {
            if (!SetProperty(ref _selectedSubject, value)) return;
            OnPropertyChanged(nameof(Topics));
            OnPropertyChanged(nameof(SubjectTitle));
        }
    }
    public LearningTopic? Topic { get => _topic; private set => SetProperty(ref _topic, value); }
    public LearningTask? CurrentTask { get => _currentTask; private set => SetProperty(ref _currentTask, value); }
    public ExplanationContent? Explanation { get => _explanation; private set => SetProperty(ref _explanation, value); }
    public string Answer { get => _answer; set => SetProperty(ref _answer, value); }
    public string Feedback { get => _feedback; private set => SetProperty(ref _feedback, value); }
    public string Hint { get => _hint; private set => SetProperty(ref _hint, value); }
    public int HintsUsed { get => _hintsUsed; private set => SetProperty(ref _hintsUsed, value); }
    public bool TeachUntilSolved
    {
        get => _teachUntilSolved;
        set
        {
            if (!SetProperty(ref _teachUntilSolved, value)) return;
            OnPropertyChanged(nameof(ModeText));
            OnPropertyChanged(nameof(TeachModeButtonText));
        }
    }
    public bool MainProgramOnly { get => _mainProgramOnly; private set { if (SetProperty(ref _mainProgramOnly, value)) { OnPropertyChanged(nameof(ModeText)); OnPropertyChanged(nameof(ProgramModeButtonText)); } } }
    public string ProgramModeButtonText => MainProgramOnly ? "Фундамент и диагностика" : "Вернуться в основную программу";
    public string ModeText => $"{(MainProgramOnly ? "ОСНОВНАЯ ПРОГРАММА · Advanced/Exam" : "ФУНДАМЕНТ И ДИАГНОСТИКА · все уровни")} · {(TeachUntilSolved ? "учи, пока не решу" : "свободная практика")}";
    public string ProgressText => Topic is null ? string.Empty : $"Решено в этой сессии: {_solvedTasks.Count}/{GetLessonTasks(Topic.Id).Count}";
    public string SessionProgressValue => Topic is null ? "0/0" : $"{_solvedTasks.Count}/{GetLessonTasks(Topic.Id).Count}";
    public string TaskPositionText
    {
        get
        {
            if (Topic is null || CurrentTask is null) return string.Empty;
            var tasks = GetLessonTasks(Topic.Id);
            var index = tasks.ToList().FindIndex(task => task.Id == CurrentTask.Id);
            return $"Задание {(index < 0 ? 0 : index + 1)} из {tasks.Count}";
        }
    }
    public string MaterialStatusText => CurrentTask?.Metadata is { } metadata
        ? $"{metadata.Year} · {metadata.Source} · {(metadata.IsOfficial ? "официальный источник" : "не официальный материал ФИПИ")}"
        : string.Empty;

    public string SubjectTitle => Subjects.FirstOrDefault(subject => subject.Subject.Id == SelectedSubject)?.Subject.Name ?? SelectedSubject.ToString();
    public TopicAccessItem? CurrentTopicItem => Topic is null ? null : TopicItems.FirstOrDefault(item => item.Topic.Id == Topic.Id);
    public double TopicMastery => Math.Clamp(CurrentTopicItem?.Mastery ?? 0, 0, 1);
    public string TopicMasteryText => $"Освоение темы · {TopicMastery:P0}";
    public string LessonSummary => string.IsNullOrWhiteSpace(Topic?.Summary) ? "Выбери тему в оглавлении, чтобы начать урок." : Topic!.Summary;
    public string LessonExample => Topic?.Content.SimpleExample ?? string.Empty;
    public string LessonWhy => Topic?.Content.WhyItWorks ?? string.Empty;
    public IReadOnlyList<string> LessonSteps => Topic?.Content.StepByStep ?? Array.Empty<string>();
    public IReadOnlyList<string> LessonMistakes => Topic?.Content.CommonMistakes ?? Array.Empty<string>();
    public bool HasLessonSteps => LessonSteps.Count > 0;
    public bool HasLessonMistakes => LessonMistakes.Count > 0;
    public bool HasChoices => CurrentTask is { Choices.Count: > 0 };
    public string ExplanationStyleText => Explanation?.Style switch
    {
        ExplanationStyle.Analogy => "Аналогия",
        ExplanationStyle.Visualization => "Визуализация",
        ExplanationStyle.Scientific => "Научное объяснение",
        ExplanationStyle.Examples => "Примеры",
        ExplanationStyle.StepByStep => "По шагам",
        ExplanationStyle.WhyItWorks => "Почему работает",
        ExplanationStyle.Practice => "Практика",
        _ => "Простое объяснение"
    };
    public string TeachModeButtonText => TeachUntilSolved ? "Учи, пока не решу" : "Свободная практика";
    public string TaskDifficultyText => CurrentTask is null ? string.Empty : DifficultyText(CurrentTask.Difficulty);

    public RelayCommand<SubjectId> SelectSubjectCommand { get; }
    public RelayCommand<string> PickChoiceCommand { get; }
    public RelayCommand<TopicAccessItem> SelectTopicCommand { get; }
    public RelayCommand<ExplanationStyle> ExplainCommand { get; }
    public RelayCommand NotUnderstoodCommand { get; }
    public RelayCommand SimplerCommand { get; }
    public RelayCommand DifferentCommand { get; }
    public RelayCommand ExampleCommand { get; }
    public RelayCommand StepsCommand { get; }
    public RelayCommand WhyCommand { get; }
    public RelayCommand PracticeCommand { get; }
    public RelayCommand HintCommand { get; }
    public AsyncRelayCommand SubmitCommand { get; }
    public RelayCommand NextTaskCommand { get; }
    public RelayCommand SimilarTaskCommand { get; }
    public RelayCommand CheckUnderstandingCommand { get; }
    public RelayCommand ToggleTeachModeCommand { get; }
    public RelayCommand ToggleProgramModeCommand { get; }
    public AsyncRelayCommand OpenErrorsCommand { get; }

    public override async Task OnNavigatedAsync(object? parameter, CancellationToken cancellationToken = default) => await RunSafeAsync(async () =>
    {
        var topicId = parameter switch
        {
            string value => value,
            LearningTopic value => value.Id,
            StudyMission value => value.TopicId,
            ErrorEntry value => _catalog.FindTask(value.TaskId)?.TopicId ?? value.TopicId,
            _ => null
        };
        var taskId = parameter is ErrorEntry error ? error.TaskId : null;
        if (parameter is SubjectId subject)
        {
            await SelectSubjectAsync(subject, cancellationToken);
            return;
        }
        if (!string.IsNullOrWhiteSpace(topicId) && _catalog.FindTopic(topicId) is { } requested)
        {
            // A saved error must remain reviewable even when its topic is not confident yet.
            await SelectTopicAsync(requested, taskId, cancellationToken, allowLocked: taskId is not null);
            return;
        }
        await SelectSubjectAsync(SelectedSubject, cancellationToken);
    });

    private async Task SelectSubjectAsync(SubjectId subject, CancellationToken cancellationToken = default)
    {
        var progress = await GetProgressAsync(cancellationToken);
        SelectedSubject = subject;
        TopicItems = _access.GetTopics(subject, _main.ProfileId, progress);
        var first = TopicItems.FirstOrDefault(item => item.IsUnlocked && GetLessonTasks(item.Topic.Id).Count > 0);
        if (first is not null)
        {
            await SelectTopicAsync(first.Topic, null, cancellationToken, progress: progress);
            return;
        }
        ClearLesson();
        StatusMessage = MainProgramOnly
            ? "Пока нет открытого комплексного модуля. Пройди диагностику или включи «Фундамент и диагностика», чтобы подготовить prerequisites."
            : "Для этого предмета пока нет доступной темы. Проверь связи курса.";
    }

    internal async Task SelectTopicAsync(
        LearningTopic? topic,
        string? taskId = null,
        CancellationToken cancellationToken = default,
        bool allowLocked = false,
        IReadOnlyCollection<TopicProgress>? progress = null)
    {
        if (topic is null) return;
        progress ??= await GetProgressAsync(cancellationToken);
        SelectedSubject = topic.SubjectId;
        TopicItems = _access.GetTopics(topic.SubjectId, _main.ProfileId, progress);
        var access = TopicItems.FirstOrDefault(item => item.Topic.Id == topic.Id)
            ?? throw new KeyNotFoundException($"Topic {topic.Id} is not registered.");
        if (!access.IsUnlocked && !allowLocked)
        {
            ClearLesson();
            Feedback = access.PrerequisiteText;
            StatusMessage = "Тема заблокирована: сначала освоь необходимые связи в дереве навыков.";
            return;
        }

        _topicId = topic.Id;
        Topic = topic;
        _solvedTasks.Clear(); _revision = 0; HintsUsed = 0; Hint = string.Empty; Feedback = string.Empty; Answer = string.Empty;
        Explain(ExplanationStyle.Simple);
        var tasks = allowLocked && taskId is not null ? _catalog.GetTasks(topic.Id) : GetLessonTasks(topic.Id);
        CurrentTask = tasks.FirstOrDefault(task => task.Id == taskId) ?? tasks.FirstOrDefault();
        _stopwatch.Restart();
        NotifyTaskProperties();
        if (CurrentTask is null)
        {
            Feedback = MainProgramOnly
                ? "В основной программе для этой темы пока нет комплексного модуля. Включи «Фундамент и диагностика» или выбери другую тему."
                : "Для этой темы пока нет заданий.";
            StatusMessage = Feedback;
        }
        else if (allowLocked) StatusMessage = "Открыто повторение сохранённой ошибки; обычный доступ к теме по-прежнему проверяется.";
        await Task.CompletedTask;
    }

    private async Task<IReadOnlyCollection<TopicProgress>> GetProgressAsync(CancellationToken cancellationToken)
    {
        var progress = await _unitOfWork.Repository<TopicProgress>().GetAllAsync(cancellationToken);
        return progress.Where(item => item.ProfileId == _main.ProfileId).ToArray();
    }

    private void ClearLesson()
    {
        _topicId = string.Empty;
        Topic = null;
        CurrentTask = null;
        Explanation = null;
        Answer = string.Empty;
        Hint = string.Empty;
        Feedback = string.Empty;
        NotifyTaskProperties();
    }

    private void Explain(ExplanationStyle style)
    {
        if (string.IsNullOrEmpty(_topicId)) return;
        Explanation = _explainer.Explain(_topicId, style, mainProgramOnly: MainProgramOnly);
        OnPropertyChanged(nameof(ExplanationStyleText));
        StatusMessage = $"Способ объяснения: {ExplanationStyleText}";
    }

    private void ExplainDifferently()
    {
        if (string.IsNullOrEmpty(_topicId)) return;
        _revision++;
        var current = Explanation?.Style ?? ExplanationStyle.Simple;
        Explanation = _explainer.ExplainDifferently(_topicId, current, _revision, MainProgramOnly);
        StatusMessage = "Мы изменили способ объяснения, аналогию и последовательность рассуждений — тот же текст не повторяется.";
    }

    private void ExplainSimpler()
    {
        if (Topic is null) return;
        var content = Topic.Content;
        Explanation = _explainer.Explain(_topicId, ExplanationStyle.Simple, mainProgramOnly: MainProgramOnly);
        Feedback = "ЕЩЁ ПРОЩЕ\n" + content.SimpleExplanation + "\n\nВыполни по шагам:\n" + string.Join("\n", content.StepByStep.Select((step, index) => $"{index + 1}) {step}"));
    }

    private void ShowHint()
    {
        if (CurrentTask is null) return;
        HintsUsed++;
        Hint = CurrentTask.Hint;
    }

    private async Task SubmitAsync()
    {
        if (CurrentTask is null || string.IsNullOrWhiteSpace(_topicId)) return;
        _stopwatch.Stop();
        try
        {
            var result = await _orchestrator.SubmitAnswerAsync(_main.ProfileId, CurrentTask.Id, Answer, (int)_stopwatch.Elapsed.TotalSeconds, HintsUsed);
            var category = result.ErrorEntry is null ? string.Empty : $"\nПричина: {result.ErrorEntry.Category}.";
            var solution = CurrentTask.SolutionSteps.Count == 0 ? string.Empty :
                "\n\nПо шагам:\n" + string.Join("\n", CurrentTask.SolutionSteps.Select((step, index) => $"{index + 1}) {step}"));
            Feedback = $"{(result.Grade.IsCorrect ? "ВЕРНО" : result.RequiresHumanReview ? "НУЖНА ПРОВЕРКА ЭКСПЕРТА" : "ПОКА НЕ ВЕРНО")}\n{result.Grade.Feedback}\n\nРазбор: {CurrentTask.Explanation}{solution}{category}\n\nXP: +{result.AwardedXp}. Монеты: +{result.AwardedCoins}. Стадия: {result.Stage}. Освоение: {result.Mastery:P0}.";
            if (result.Grade.IsCorrect) _solvedTasks.Add(CurrentTask.Id);
            else if (TeachUntilSolved && !result.RequiresHumanReview)
            {
                ExplainDifferently();
                Feedback += "\n\nРежим «пока не решу»: мы сменили объяснение. Попробуй ещё раз или открой подсказку; пропустить задание кнопкой «Следующее» нельзя.";
            }
            StatusMessage = result.UnlockedAchievements.Count > 0 ? "Достижение: " + string.Join(", ", result.UnlockedAchievements) : "Ответ сохранён в SQLite.";
            await _main.RefreshProfileAsync();
            NotifyTaskProperties();
        }
        finally
        {
            _stopwatch.Restart();
        }
    }

    private async Task ToggleProgramModeAsync()
    {
        MainProgramOnly = !MainProgramOnly;
        await SelectSubjectAsync(SelectedSubject);
        if (CurrentTask is not null)
            StatusMessage = MainProgramOnly ? "Открыта основная программа: только комплексные задания Advanced/Exam." : "Открыты фундамент и диагностика: доступны задания всех уровней.";
    }

    internal async Task NextTaskAsync()
    {
        if (Topic is null) return;
        var tasks = GetLessonTasks(Topic.Id);
        if (TeachUntilSolved && CurrentTask is not null && !_solvedTasks.Contains(CurrentTask.Id))
        {
            Feedback = "Сначала реши текущее задание. В свободной практике его можно пропустить.";
            ExplainDifferently();
            return;
        }
        var next = tasks.FirstOrDefault(task => task.Id != CurrentTask?.Id && !_solvedTasks.Contains(task.Id))
            ?? tasks.FirstOrDefault(task => task.Id != CurrentTask?.Id)
            ?? tasks.FirstOrDefault();
        if (next is null) return;
        SetTask(next);
        await Task.CompletedTask;
    }

    internal async Task SimilarTaskAsync()
    {
        if (Topic is null || CurrentTask is null) return;
        if (TeachUntilSolved && !_solvedTasks.Contains(CurrentTask.Id))
        {
            Feedback = "Сначала реши текущее задание: «Похожее задание» тоже не позволяет пропустить его в режиме «пока не решу».";
            ExplainDifferently();
            return;
        }
        var tasks = GetLessonTasks(Topic.Id);
        var next = tasks.Where(task => task.Id != CurrentTask.Id).OrderBy(task => Math.Abs((int)task.Difficulty - (int)CurrentTask.Difficulty)).FirstOrDefault() ?? CurrentTask;
        SetTask(next);
        Feedback = "Похожее задание. Сначала выбери метод, потом вычисляй.";
        await Task.CompletedTask;
    }

    internal IReadOnlyList<LearningTask> GetLessonTasks(string topicId) =>
        MainProgramOnly ? _catalog.GetMainProgramTasks(topicId) : _catalog.GetTasks(topicId);

    private void SetTask(LearningTask task)
    {
        CurrentTask = task;
        Answer = string.Empty; Hint = string.Empty; HintsUsed = 0; Feedback = string.Empty;
        _stopwatch.Restart();
        NotifyTaskProperties();
    }

    private void NotifyTaskProperties()
    {
        OnPropertyChanged(nameof(ProgressText));
        OnPropertyChanged(nameof(SessionProgressValue));
        OnPropertyChanged(nameof(ModeText));
        OnPropertyChanged(nameof(TaskPositionText));
        OnPropertyChanged(nameof(MaterialStatusText));
        OnPropertyChanged(nameof(ProgramModeButtonText));
        OnPropertyChanged(nameof(CurrentTopicItem));
        OnPropertyChanged(nameof(TopicMastery));
        OnPropertyChanged(nameof(TopicMasteryText));
        OnPropertyChanged(nameof(LessonSummary));
        OnPropertyChanged(nameof(LessonExample));
        OnPropertyChanged(nameof(LessonWhy));
        OnPropertyChanged(nameof(LessonSteps));
        OnPropertyChanged(nameof(LessonMistakes));
        OnPropertyChanged(nameof(HasLessonSteps));
        OnPropertyChanged(nameof(HasLessonMistakes));
        OnPropertyChanged(nameof(HasChoices));
        OnPropertyChanged(nameof(TaskDifficultyText));
        OnPropertyChanged(nameof(ExplanationStyleText));
    }

    private void CheckUnderstanding()
    {
        if (CurrentTask is null) return;
        Feedback = $"ПРОВЕРЬ СЕБЯ\n{Topic?.Content.PracticePrompt}\n\nТекущее задание: {CurrentTask.Prompt}\nОтветь без подсказки, затем нажми «Проверить ответ».";
        Explain(ExplanationStyle.Practice);
    }

    private static string DifficultyText(Difficulty difficulty) => difficulty switch
    {
        Difficulty.Foundation => "фундамент",
        Difficulty.Basic => "базовый",
        Difficulty.Intermediate => "средний",
        Difficulty.Advanced => "продвинутый",
        Difficulty.Exam => "экзаменационный",
        _ => difficulty.ToString()
    };
}
