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
    private readonly MainViewModel _main;
    private readonly INavigationService _navigation;
    private readonly Stopwatch _stopwatch = new();
    private readonly HashSet<string> _solvedTasks = new(StringComparer.Ordinal);
    private string _topicId = string.Empty;
    private LearningTopic? _topic;
    private LearningTask? _currentTask;
    private ExplanationContent? _explanation;
    private SubjectId _selectedSubject = SubjectId.Mathematics;
    private string _answer = string.Empty;
    private string _feedback = string.Empty;
    private string _hint = string.Empty;
    private int _hintsUsed;
    private int _revision;
    private bool _teachUntilSolved = true;

    public LessonViewModel(IContentCatalog catalog, SuperExplainer explainer, LearningOrchestrator orchestrator, MainViewModel main, INavigationService navigation)
    {
        _catalog = catalog; _explainer = explainer; _orchestrator = orchestrator; _main = main; _navigation = navigation;
        Subjects = catalog.Subjects;
        SelectSubjectCommand = new RelayCommand<SubjectId>(subject => SelectSubject(subject));
        SelectTopicCommand = new RelayCommand<LearningTopic>(topic => _ = RunSafeAsync(() => SelectTopicAsync(topic)));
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
        ToggleTeachModeCommand = new RelayCommand(() => TeachUntilSolved = !TeachUntilSolved);
        OpenErrorsCommand = SafeCommand(() => _navigation.NavigateAsync("Errors"));
    }

    public IReadOnlyList<ISubjectCatalog> Subjects { get; }
    public IReadOnlyList<LearningTopic> Topics => _catalog.GetTopics(SelectedSubject);
    public SubjectId SelectedSubject { get => _selectedSubject; private set { if (SetProperty(ref _selectedSubject, value)) OnPropertyChanged(nameof(Topics)); } }
    public LearningTopic? Topic { get => _topic; private set => SetProperty(ref _topic, value); }
    public LearningTask? CurrentTask { get => _currentTask; private set => SetProperty(ref _currentTask, value); }
    public ExplanationContent? Explanation { get => _explanation; private set => SetProperty(ref _explanation, value); }
    public string Answer { get => _answer; set => SetProperty(ref _answer, value); }
    public string Feedback { get => _feedback; private set => SetProperty(ref _feedback, value); }
    public string Hint { get => _hint; private set => SetProperty(ref _hint, value); }
    public int HintsUsed { get => _hintsUsed; private set => SetProperty(ref _hintsUsed, value); }
    public bool TeachUntilSolved { get => _teachUntilSolved; set => SetProperty(ref _teachUntilSolved, value); }
    public string ModeText => TeachUntilSolved ? "УЧИ МЕНЯ, ПОКА Я НЕ СМОГУ РЕШИТЬ САМ: включён" : "Свободная практика";
    public string ProgressText => Topic is null ? string.Empty : $"Решено в этой сессии: {_solvedTasks.Count}/{ _catalog.GetTasks(Topic.Id).Count}";
    public RelayCommand<SubjectId> SelectSubjectCommand { get; }
    public RelayCommand<LearningTopic> SelectTopicCommand { get; }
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
    public AsyncRelayCommand OpenErrorsCommand { get; }

    public override async Task OnNavigatedAsync(object? parameter, CancellationToken cancellationToken = default) => await RunSafeAsync(() =>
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
        if (!string.IsNullOrWhiteSpace(topicId) && _catalog.FindTopic(topicId) is { } requested)
        {
            SelectedSubject = requested.SubjectId;
            return SelectTopicAsync(requested, taskId);
        }
        var first = _catalog.GetTopics(SelectedSubject).FirstOrDefault();
        return first is null ? Task.CompletedTask : SelectTopicAsync(first);
    });

    private void SelectSubject(SubjectId subject)
    {
        SelectedSubject = subject;
        var first = Topics.FirstOrDefault();
        if (first is not null) _ = RunSafeAsync(() => SelectTopicAsync(first));
    }

    private async Task SelectTopicAsync(LearningTopic? topic, string? taskId = null)
    {
        if (topic is null) return;
        _topicId = topic.Id;
        Topic = topic;
        SelectedSubject = topic.SubjectId;
        _solvedTasks.Clear(); _revision = 0; HintsUsed = 0; Hint = string.Empty; Feedback = string.Empty; Answer = string.Empty;
        Explain(ExplanationStyle.Simple);
        var tasks = _catalog.GetTasks(topic.Id);
        CurrentTask = tasks.FirstOrDefault(task => task.Id == taskId) ?? tasks.FirstOrDefault();
        _stopwatch.Restart();
        OnPropertyChanged(nameof(ProgressText)); OnPropertyChanged(nameof(ModeText));
        await Task.CompletedTask;
    }

    private void Explain(ExplanationStyle style)
    {
        if (string.IsNullOrEmpty(_topicId)) return;
        Explanation = _explainer.Explain(_topicId, style);
        StatusMessage = $"Способ объяснения: {style}";
    }

    private void ExplainDifferently()
    {
        if (string.IsNullOrEmpty(_topicId)) return;
        _revision++;
        var current = Explanation?.Style ?? ExplanationStyle.Simple;
        Explanation = _explainer.ExplainDifferently(_topicId, current, _revision);
        StatusMessage = "Мы изменили способ объяснения, аналогию и последовательность рассуждений — тот же текст не повторяется.";
    }

    private void ExplainSimpler()
    {
        if (Topic is null) return;
        var content = Topic.Content;
        Explanation = _explainer.Explain(_topicId, ExplanationStyle.Simple);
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
        var result = await _orchestrator.SubmitAnswerAsync(_main.ProfileId, CurrentTask.Id, Answer, (int)_stopwatch.Elapsed.TotalSeconds, HintsUsed);
        var category = result.ErrorEntry is null ? string.Empty : $"\nПричина: {result.ErrorEntry.Category}.";
        Feedback = $"{(result.Grade.IsCorrect ? "ВЕРНО" : result.RequiresHumanReview ? "НУЖНА ПРОВЕРКА ЭКСПЕРТА" : "ПОКА НЕ ВЕРНО")}\n{result.Grade.Feedback}\n\nРазбор: {CurrentTask.Explanation}{category}\n\nXP: +{result.AwardedXp}. Стадия: {result.Stage}. Освоение: {result.Mastery:P0}.";
        if (result.Grade.IsCorrect) _solvedTasks.Add(CurrentTask.Id);
        StatusMessage = result.UnlockedAchievements.Count > 0 ? "Достижение: " + string.Join(", ", result.UnlockedAchievements) : "Ответ сохранён в SQLite.";
        await _main.RefreshProfileAsync();
        OnPropertyChanged(nameof(ProgressText));
        _stopwatch.Restart();
    }

    private async Task NextTaskAsync()
    {
        if (Topic is null) return;
        var tasks = _catalog.GetTasks(Topic.Id);
        var next = tasks.FirstOrDefault(task => !_solvedTasks.Contains(task.Id)) ?? tasks.FirstOrDefault(task => task.Id != CurrentTask?.Id) ?? tasks.FirstOrDefault();
        if (next is null) return;
        CurrentTask = next; Answer = string.Empty; Hint = string.Empty; HintsUsed = 0; Feedback = string.Empty; _stopwatch.Restart();
        OnPropertyChanged(nameof(ProgressText));
        await Task.CompletedTask;
    }

    private async Task SimilarTaskAsync()
    {
        if (Topic is null || CurrentTask is null) return;
        var tasks = _catalog.GetTasks(Topic.Id);
        var next = tasks.Where(task => task.Id != CurrentTask.Id).OrderBy(task => Math.Abs((int)task.Difficulty - (int)CurrentTask.Difficulty)).FirstOrDefault() ?? CurrentTask;
        CurrentTask = next; Answer = string.Empty; Hint = string.Empty; HintsUsed = 0; Feedback = "Похожее задание. Сначала выбери метод, потом вычисляй.";
        _stopwatch.Restart();
        await Task.CompletedTask;
    }

    private void CheckUnderstanding()
    {
        if (CurrentTask is null) return;
        Feedback = $"ПРОВЕРЬ СЕБЯ\n{Topic?.Content.PracticePrompt}\n\nТекущее задание: {CurrentTask.Prompt}\nОтветь без подсказки, затем нажми «Проверить ответ».";
        Explain(ExplanationStyle.Practice);
    }
}
