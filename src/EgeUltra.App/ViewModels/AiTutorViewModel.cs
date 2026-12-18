using System.Collections.ObjectModel;
using EgeUltra.AI;
using EgeUltra.App.Services;
using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Content;
using EgeUltra.Core.Models;

namespace EgeUltra.App.ViewModels;

public sealed record ChatMessage(string Author, string Text, bool IsAi, string Provider);

public sealed class AiTutorViewModel : ViewModelBase
{
    private readonly TutorRouter _router;
    private readonly IContentCatalog _catalog;
    private readonly IUnitOfWork _unitOfWork;
    private readonly MainViewModel _main;
    private readonly INavigationService _navigation;
    private string _message = string.Empty;
    private LearningTopic? _selectedTopic;
    private ExplanationStyle _selectedStyle = ExplanationStyle.Simple;
    private string _connectionText = string.Empty;

    public AiTutorViewModel(TutorRouter router, IContentCatalog catalog, IUnitOfWork unitOfWork, MainViewModel main, INavigationService navigation)
    {
        _router = router; _catalog = catalog; _unitOfWork = unitOfWork; _main = main; _navigation = navigation;
        SendCommand = SafeCommand(() => SendAsync(false));
        SendLocalCommand = SafeCommand(() => SendAsync(true));
        ClearCommand = new RelayCommand(() => Conversation.Clear());
        SettingsCommand = SafeCommand(() => _navigation.NavigateAsync("Settings"));
    }

    public ObservableCollection<ChatMessage> Conversation { get; } = new();
    public IReadOnlyList<LearningTopic> Topics => _catalog.Subjects.SelectMany(subject => subject.Topics).OrderBy(topic => topic.SubjectId).ThenBy(topic => topic.Order).ToArray();
    public IReadOnlyList<ExplanationStyle> Styles => Enum.GetValues<ExplanationStyle>();
    public string Message { get => _message; set => SetProperty(ref _message, value); }
    public LearningTopic? SelectedTopic { get => _selectedTopic; set => SetProperty(ref _selectedTopic, value); }
    public ExplanationStyle SelectedStyle { get => _selectedStyle; set => SetProperty(ref _selectedStyle, value); }
    public string ConnectionText { get => _connectionText; private set => SetProperty(ref _connectionText, value); }
    public AsyncRelayCommand SendCommand { get; }
    public AsyncRelayCommand SendLocalCommand { get; }
    public RelayCommand ClearCommand { get; }
    public AsyncRelayCommand SettingsCommand { get; }

    public override async Task OnNavigatedAsync(object? parameter, CancellationToken cancellationToken = default) => await RunSafeAsync(async () =>
    {
        var profile = await _unitOfWork.Repository<UserProfile>().GetByIdAsync(_main.ProfileId, cancellationToken);
        if (profile is not null) _router.ConfigureConnected(profile.AiEndpoint, profile.AiModel);
        if (parameter is string topicId) SelectedTopic = _catalog.FindTopic(topicId);
        ConnectionText = _router.ConnectionDescription;
    });

    private async Task SendAsync(bool local)
    {
        if (string.IsNullOrWhiteSpace(Message)) return;
        var text = Message.Trim();
        Conversation.Add(new ChatMessage("Ты", text, false, "Пользователь"));
        var history = Conversation.Where(message => !message.IsAi).Select(message => message.Text).ToArray();
        var request = new TutorRequest(text, SelectedTopic?.Id, SelectedStyle, history, _main.ProfileId);
        var response = local ? await _router.RespondLocalAsync(request) : await _router.RespondAsync(request);
        Conversation.Add(new ChatMessage(response.UsedConnectedAi ? "AI" : "Локальный репетитор", response.Text + (response.Disclaimer is null ? string.Empty : "\n\n" + response.Disclaimer), true, response.ProviderKind.ToString()));
        Message = string.Empty;
        ConnectionText = _router.ConnectionDescription;
    }
}
