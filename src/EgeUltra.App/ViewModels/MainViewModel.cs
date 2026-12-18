using EgeUltra.App.Services;
using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Models;
using Microsoft.Extensions.DependencyInjection;

namespace EgeUltra.App.ViewModels;

public sealed record NavigationItem(string Key, string Title, string Icon, string Group, bool IsActive = false)
{
    public string ShortTitle => Key switch
    {
        "Dashboard" => "Обзор",
        "Plan" => "План",
        "Exam" => "Экзамен",
        "Progress" => "Прогресс",
        _ => Title
    };
}

public sealed class MainViewModel : ViewModelBase, INavigationService
{
    private readonly IServiceProvider _services;
    private IReadOnlyList<NavigationItem> _navigationItems = Array.Empty<NavigationItem>();
    private ViewModelBase? _currentViewModel;
    private UserProfile? _profile;
    private int _coins;
    private string _equippedBadge = string.Empty;

    public MainViewModel(IServiceProvider services)
    {
        _services = services;
        NavigationItems = new[]
        {
            new NavigationItem("Dashboard", "Главная", "⌂", "ОБЗОР"),
            new NavigationItem("Plan", "План на сегодня", "✓", "ОБУЧЕНИЕ"),
            new NavigationItem("Diagnostics", "Диагностика", "◎", "ОБУЧЕНИЕ"),
            new NavigationItem("Lesson", "Уроки", "▶", "ОБУЧЕНИЕ"),
            new NavigationItem("Skills", "Дерево навыков", "⑂", "ОБУЧЕНИЕ"),
            new NavigationItem("Errors", "Книга ошибок", "!", "ПРАКТИКА"),
            new NavigationItem("Bosses", "Битвы с боссами", "♜", "ПРАКТИКА"),
            new NavigationItem("Exam", "Пробный ЕГЭ", "▣", "ПРАКТИКА"),
            new NavigationItem("Progress", "Мой прогресс", "↗", "ПРАКТИКА"),
            new NavigationItem("Shop", "Магазин", "◇", "ПРАКТИКА"),
            new NavigationItem("CodeLab", "Python Code Lab", "</>", "ЛАБОРАТОРИИ"),
            new NavigationItem("MathLab", "3D Math Lab", "△", "ЛАБОРАТОРИИ"),
            new NavigationItem("Essay", "Редактор сочинений", "✎", "ЛАБОРАТОРИИ"),
            new NavigationItem("Calendar", "Календарь", "▦", "ПЛАНИРОВАНИЕ"),
            new NavigationItem("AiTutor", "AI Tutor", "✦", "ПЛАНИРОВАНИЕ"),
            new NavigationItem("Settings", "Настройки", "⚙", "СИСТЕМА")
        };
        NavigateCommand = new RelayCommand<string>(key =>
        {
            if (!string.IsNullOrWhiteSpace(key)) _ = RunSafeAsync(() => NavigateAsync(key));
        });
    }

    public IReadOnlyList<NavigationItem> NavigationItems { get => _navigationItems; private set => SetProperty(ref _navigationItems, value); }
    public IReadOnlyList<NavigationItem> PrimaryNavigationItems => NavigationItems
        .Where(item => item.Key is "Dashboard" or "Plan" or "Lesson" or "Exam" or "Progress" or "Shop").ToArray();
    public RelayCommand<string> NavigateCommand { get; }
    public Guid ProfileId { get; private set; }
    public UserProfile? Profile { get => _profile; private set => SetProperty(ref _profile, value); }
    public ViewModelBase? CurrentViewModel { get => _currentViewModel; private set => SetProperty(ref _currentViewModel, value); }
    public string ProfileName => Profile?.DisplayName ?? "Ученик";
    public int Level => Profile?.Level ?? 1;
    public int Xp => Profile?.Xp ?? 0;
    public string LevelText => $"Уровень {Level} · {Xp:N0} XP";
    public int Coins { get => _coins; private set => SetProperty(ref _coins, value); }
    public string EquippedBadge { get => _equippedBadge; private set { if (SetProperty(ref _equippedBadge, value)) OnPropertyChanged(nameof(BadgeText)); } }
    public string BadgeText => string.IsNullOrEmpty(EquippedBadge) ? "Бейдж не выбран" : $"Бейдж: {EquippedBadge}";

    public async Task InitializeAsync(Guid profileId, CancellationToken cancellationToken = default)
    {
        var profiles = _services.GetRequiredService<EgeUltra.Core.Services.ProfileService>();
        var profile = await profiles.GetRequiredAsync(profileId, cancellationToken);
        ProfileId = profileId;
        Profile = profile;
        NotifyProfileProperties();
        await RefreshWalletAsync(cancellationToken);
        await NavigateAsync("Dashboard", null, cancellationToken);
    }

    public async Task NavigateAsync(string key, object? parameter = null, CancellationToken cancellationToken = default)
    {
        ViewModelBase viewModel = key switch
        {
            "Dashboard" => _services.GetRequiredService<DashboardViewModel>(),
            "Plan" => _services.GetRequiredService<DailyPlanViewModel>(),
            "Diagnostics" => _services.GetRequiredService<DiagnosticViewModel>(),
            "Lesson" => _services.GetRequiredService<LessonViewModel>(),
            "Skills" => _services.GetRequiredService<SkillTreeViewModel>(),
            "Errors" => _services.GetRequiredService<ErrorBookViewModel>(),
            "Bosses" => _services.GetRequiredService<BossViewModel>(),
            "Exam" => _services.GetRequiredService<ExamViewModel>(),
            "Progress" => _services.GetRequiredService<ProgressViewModel>(),
            "Shop" => _services.GetRequiredService<ShopViewModel>(),
            "CodeLab" => _services.GetRequiredService<CodeLabViewModel>(),
            "MathLab" => _services.GetRequiredService<MathLabViewModel>(),
            "Essay" => _services.GetRequiredService<EssayViewModel>(),
            "Calendar" => _services.GetRequiredService<CalendarViewModel>(),
            "AiTutor" => _services.GetRequiredService<AiTutorViewModel>(),
            "Settings" => _services.GetRequiredService<SettingsViewModel>(),
            _ => throw new ArgumentException($"Unknown navigation key: {key}", nameof(key))
        };
        await viewModel.OnNavigatedAsync(parameter, cancellationToken);
        if (CurrentViewModel is IDisposable disposable) disposable.Dispose();
        CurrentViewModel = viewModel;
        UpdateNavigationState(key);
        StatusMessage = string.Empty;
        ErrorMessage = string.Empty;
    }

    public async Task RefreshProfileAsync(CancellationToken cancellationToken = default)
    {
        if (ProfileId == Guid.Empty) throw new InvalidOperationException("Profile is not initialized.");
        Profile = await _services.GetRequiredService<EgeUltra.Core.Services.ProfileService>().GetRequiredAsync(ProfileId, cancellationToken);
        NotifyProfileProperties();
        await RefreshWalletAsync(cancellationToken);
    }

    private void UpdateNavigationState(string key)
    {
        NavigationItems = NavigationItems.Select(item => item with { IsActive = item.Key == key }).ToArray();
        OnPropertyChanged(nameof(PrimaryNavigationItems));
    }

    private async Task RefreshWalletAsync(CancellationToken cancellationToken)
    {
        var wallet = await _services.GetRequiredService<IShopService>().GetWalletAsync(ProfileId, cancellationToken);
        Coins = wallet.Balance;
        EquippedBadge = wallet.EquippedBadge;
    }

    private void NotifyProfileProperties()
    {
        OnPropertyChanged(nameof(ProfileName));
        OnPropertyChanged(nameof(Level));
        OnPropertyChanged(nameof(Xp));
        OnPropertyChanged(nameof(LevelText));
    }
}
