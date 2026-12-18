using EgeUltra.Adaptive.Placement;
using EgeUltra.App.Services;
using EgeUltra.Core.Content;
using EgeUltra.Core.Diagnostics;

namespace EgeUltra.App.ViewModels;

public sealed class DiagnosticViewModel : ViewModelBase
{
    private readonly DiagnosticService _diagnostics;
    private readonly MainViewModel _main;
    private readonly INavigationService _navigation;
    private DiagnosticSession? _session;
    private DiagnosticResult? _result;
    private int _currentIndex;
    private string _answer = string.Empty;

    public DiagnosticViewModel(DiagnosticService diagnostics, MainViewModel main, INavigationService navigation)
    {
        _diagnostics = diagnostics; _main = main; _navigation = navigation;
        NextCommand = SafeCommand(NextAsync);
        PreviousCommand = new RelayCommand(Previous);
        FinishCommand = SafeCommand(FinishAsync);
        RestartCommand = SafeCommand(RestartAsync);
        StartLessonCommand = SafeCommand(StartLessonAsync);
    }

    public IReadOnlyList<LearningTask> Questions => _session?.Questions ?? Array.Empty<LearningTask>();
    public LearningTask? CurrentQuestion => _session is null || _currentIndex >= Questions.Count ? null : Questions[_currentIndex];
    public DiagnosticResult? Result { get => _result; private set => SetProperty(ref _result, value); }
    public string Answer { get => _answer; set => SetProperty(ref _answer, value); }
    public int CurrentIndex { get => _currentIndex; private set => SetProperty(ref _currentIndex, value); }
    public string ProgressText => Questions.Count == 0 ? string.Empty : $"Вопрос {Math.Min(CurrentIndex + 1, Questions.Count)} из {Questions.Count}";
    public bool IsFinished => Result is not null;
    public AsyncRelayCommand NextCommand { get; }
    public RelayCommand PreviousCommand { get; }
    public AsyncRelayCommand FinishCommand { get; }
    public AsyncRelayCommand RestartCommand { get; }
    public AsyncRelayCommand StartLessonCommand { get; }

    public override async Task OnNavigatedAsync(object? parameter, CancellationToken cancellationToken = default) => await RunSafeAsync(() =>
    {
        if (_session is null) _session = _diagnostics.CreateSession(_main.ProfileId);
        CurrentIndex = 0; Answer = string.Empty; Result = null;
        RaiseQuestionProperties();
        return Task.CompletedTask;
    });

    private async Task NextAsync()
    {
        SaveAnswer();
        if (_session is null) return;
        if (CurrentIndex >= Questions.Count - 1) { await FinishAsync(); return; }
        CurrentIndex++;
        Answer = GetSavedAnswer();
        RaiseQuestionProperties();
    }

    private void Previous()
    {
        SaveAnswer();
        if (CurrentIndex > 0) CurrentIndex--;
        Answer = GetSavedAnswer();
        RaiseQuestionProperties();
    }

    private async Task FinishAsync()
    {
        SaveAnswer();
        if (_session is null) return;
        Result = await _diagnostics.SubmitAsync(_session, _session.Answers);
        StatusMessage = Result.Summary;
        RaiseQuestionProperties();
        OnPropertyChanged(nameof(IsFinished));
    }

    private async Task RestartAsync()
    {
        _session = _diagnostics.CreateSession(_main.ProfileId);
        Result = null; CurrentIndex = 0; Answer = string.Empty;
        RaiseQuestionProperties(); OnPropertyChanged(nameof(IsFinished));
        await Task.CompletedTask;
    }

    private async Task StartLessonAsync()
    {
        var topic = Result?.Subjects.FirstOrDefault()?.RecommendedTopicId;
        if (topic is not null) await _navigation.NavigateAsync("Lesson", topic);
    }

    private void SaveAnswer()
    {
        if (_session is not null && CurrentQuestion is not null) _session.Answers[CurrentQuestion.Id] = Answer;
    }
    private string GetSavedAnswer() => _session is not null && CurrentQuestion is not null && _session.Answers.TryGetValue(CurrentQuestion.Id, out var answer) ? answer : string.Empty;
    private void RaiseQuestionProperties()
    {
        OnPropertyChanged(nameof(CurrentQuestion)); OnPropertyChanged(nameof(ProgressText)); OnPropertyChanged(nameof(Questions));
    }
}
