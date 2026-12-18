using EgeUltra.App.Services;
using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Content;
using EgeUltra.Core.Models;

namespace EgeUltra.App.ViewModels;

public sealed class SkillTopicItem
{
    public required LearningTopic Topic { get; init; }
    public required TopicProgress? Progress { get; init; }
    public required bool IsUnlocked { get; init; }
    public required string PrerequisiteText { get; init; }
    public SkillStage Stage => Progress?.Stage ?? SkillStage.NotStarted;
    public double Mastery => Progress?.Mastery ?? 0;
    public string StageText => Stage switch { SkillStage.NotStarted => "Не изучено", SkillStage.Learning => "Изучаю", SkillStage.Practicing => "Практикую", SkillStage.Confident => "Уверенно решаю", SkillStage.Master => "Мастер", _ => Stage.ToString() };
    public string LockText => IsUnlocked ? "Доступно" : "Сначала освоь связи";
}

public sealed class SkillTreeViewModel : ViewModelBase
{
    private readonly IContentCatalog _catalog;
    private readonly IUnitOfWork _unitOfWork;
    private readonly MainViewModel _main;
    private readonly INavigationService _navigation;
    private SubjectId _selectedSubject = SubjectId.Mathematics;
    private IReadOnlyList<SkillTopicItem> _items = Array.Empty<SkillTopicItem>();

    public SkillTreeViewModel(IContentCatalog catalog, IUnitOfWork unitOfWork, MainViewModel main, INavigationService navigation)
    {
        _catalog = catalog; _unitOfWork = unitOfWork; _main = main; _navigation = navigation;
        SelectSubjectCommand = new RelayCommand<SubjectId>(subject => _ = RunSafeAsync(() => LoadAsync(subject)));
        OpenTopicCommand = new RelayCommand<SkillTopicItem>(item => _ = RunSafeAsync(() => OpenTopicAsync(item)));
        RefreshCommand = SafeCommand(() => LoadAsync(SelectedSubject));
    }

    public SubjectId SelectedSubject { get => _selectedSubject; private set => SetProperty(ref _selectedSubject, value); }
    public IReadOnlyList<SkillTopicItem> Items { get => _items; private set => SetProperty(ref _items, value); }
    public IReadOnlyList<ISubjectCatalog> Subjects => _catalog.Subjects;
    public RelayCommand<SubjectId> SelectSubjectCommand { get; }
    public RelayCommand<SkillTopicItem> OpenTopicCommand { get; }
    public AsyncRelayCommand RefreshCommand { get; }

    public override async Task OnNavigatedAsync(object? parameter, CancellationToken cancellationToken = default) => await RunSafeAsync(() => LoadAsync(parameter is SubjectId subject ? subject : SelectedSubject, cancellationToken));

    private async Task LoadAsync(SubjectId subject, CancellationToken cancellationToken = default)
    {
        SelectedSubject = subject;
        var progress = (await _unitOfWork.Repository<TopicProgress>().GetAllAsync(cancellationToken)).Where(item => item.ProfileId == _main.ProfileId).ToArray();
        var topics = _catalog.GetTopics(subject);
        Items = topics.Select(topic =>
        {
            var state = progress.FirstOrDefault(item => item.TopicId == topic.Id);
            // A topic itself is available when all its prerequisites are confident; the first foundation topic is always available.
            var unlocked = topic.PrerequisiteIds.Count == 0 || topic.PrerequisiteIds.All(id => progress.FirstOrDefault(item => item.TopicId == id)?.Stage >= SkillStage.Confident);
            var prerequisiteText = topic.PrerequisiteIds.Count == 0 ? "Фундамент · открыто с начала" : "Требует: " + string.Join(", ", topic.PrerequisiteIds.Select(id => _catalog.FindTopic(id)?.Title ?? id));
            return new SkillTopicItem { Topic = topic, Progress = state, IsUnlocked = unlocked, PrerequisiteText = prerequisiteText };
        }).ToArray();
        StatusMessage = $"Темы: {topics.Count}. Стадии вычисляются по попыткам, времени, подсказкам и повторению.";
    }

    private async Task OpenTopicAsync(SkillTopicItem? item)
    {
        if (item is null) return;
        if (!item.IsUnlocked) { StatusMessage = "Ветка пока заблокирована: " + item.PrerequisiteText; return; }
        await _navigation.NavigateAsync("Lesson", item.Topic.Id);
    }
}
