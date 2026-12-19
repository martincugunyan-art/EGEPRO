using EgeUltra.AI;
using EgeUltra.AI.Abstractions;
using EgeUltra.App.Services;
using System.IO;
using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Exams;
using EgeUltra.Core.Models;
using EgeUltra.Core.Services;
using EgeUltra.Storage.Services;

namespace EgeUltra.App.ViewModels;

public sealed class SettingsViewModel : ViewModelBase
{
    private readonly ProfileService _profiles;
    private readonly IUnitOfWork _unitOfWork;
    private readonly MainViewModel _main;
    private readonly ThemeService _themes;
    private readonly IFileDialogService _dialogs;
    private readonly DataPortabilityService _portability;
    private readonly TutorRouter _router;
    private readonly ISecretStore _secrets;
    private readonly ExamImportService _examImports;
    private UserProfile? _profile;
    private string _displayName = string.Empty;
    private DateTime? _examDate;
    private int _dailyMinutes = 60;
    private ThemeKind _selectedTheme = ThemeKind.Light;
    private double _fontScale = 1;
    private bool _animationsEnabled = true;
    private bool _highContrast;
    private bool _reduceMotion;
    private string _pythonPath = string.Empty;
    private string _aiEndpoint = string.Empty;
    private string _aiModel = string.Empty;
    private string _apiKey = string.Empty;

    public SettingsViewModel(ProfileService profiles, IUnitOfWork unitOfWork, MainViewModel main, ThemeService themes, IFileDialogService dialogs, DataPortabilityService portability, TutorRouter router, ISecretStore secrets, ExamImportService examImports)
    {
        _profiles = profiles; _unitOfWork = unitOfWork; _main = main; _themes = themes; _dialogs = dialogs; _portability = portability; _router = router; _secrets = secrets; _examImports = examImports;
        SaveCommand = SafeCommand(SaveAsync);
        BackupCommand = SafeCommand(BackupAsync);
        RestoreCommand = SafeCommand(RestoreAsync);
        ExportCommand = SafeCommand(ExportAsync);
        ImportCommand = SafeCommand(ImportAsync);
        ImportExamCommand = SafeCommand(ImportExamAsync);
        ApplyThemeCommand = new RelayCommand(() => _themes.Apply(SelectedTheme, HighContrast));
        DeleteKeyCommand = SafeCommand(DeleteKeyAsync);
    }

    public int[] Workloads => new[] { 30, 45, 60, 90, 120, 180 };
    public IReadOnlyList<ThemeKind> Themes => Enum.GetValues<ThemeKind>();
    public string DisplayName { get => _displayName; set => SetProperty(ref _displayName, value); }
    public DateTime? ExamDate { get => _examDate; set => SetProperty(ref _examDate, value); }
    public int DailyMinutes { get => _dailyMinutes; set => SetProperty(ref _dailyMinutes, value); }
    public ThemeKind SelectedTheme { get => _selectedTheme; set => SetProperty(ref _selectedTheme, value); }
    public double FontScale { get => _fontScale; set => SetProperty(ref _fontScale, Math.Clamp(value, 0.85, 1.35)); }
    public bool AnimationsEnabled { get => _animationsEnabled; set => SetProperty(ref _animationsEnabled, value); }
    public bool HighContrast { get => _highContrast; set => SetProperty(ref _highContrast, value); }
    public bool ReduceMotion { get => _reduceMotion; set => SetProperty(ref _reduceMotion, value); }
    public string PythonPath { get => _pythonPath; set => SetProperty(ref _pythonPath, value); }
    public string AiEndpoint { get => _aiEndpoint; set => SetProperty(ref _aiEndpoint, value); }
    public string AiModel { get => _aiModel; set => SetProperty(ref _aiModel, value); }
    public string ApiKey { get => _apiKey; set => SetProperty(ref _apiKey, value); }
    public string SecretStatus => _secrets.IsAvailable ? "DPAPI доступен для текущего Windows-пользователя" : "DPAPI недоступен на этой ОС; ключ не сохраняется";
    public AsyncRelayCommand SaveCommand { get; }
    public AsyncRelayCommand BackupCommand { get; }
    public AsyncRelayCommand RestoreCommand { get; }
    public AsyncRelayCommand ExportCommand { get; }
    public AsyncRelayCommand ImportCommand { get; }
    public AsyncRelayCommand ImportExamCommand { get; }
    public RelayCommand ApplyThemeCommand { get; }
    public AsyncRelayCommand DeleteKeyCommand { get; }

    public override async Task OnNavigatedAsync(object? parameter, CancellationToken cancellationToken = default) => await RunSafeAsync(async () =>
    {
        _profile = await _unitOfWork.Repository<UserProfile>().GetByIdAsync(_main.ProfileId, cancellationToken);
        if (_profile is null) return;
        DisplayName = _profile.DisplayName; ExamDate = _profile.ExamDate; DailyMinutes = _profile.DailyMinutes; SelectedTheme = _profile.Theme;
        FontScale = _profile.FontScale; AnimationsEnabled = _profile.AnimationsEnabled; HighContrast = _profile.HighContrast; ReduceMotion = _profile.ReduceMotion;
        PythonPath = _profile.PythonExecutablePath; AiEndpoint = _profile.AiEndpoint; AiModel = _profile.AiModel;
        OnPropertyChanged(nameof(SecretStatus));
    });

    private async Task SaveAsync()
    {
        if (_profile is null) throw new InvalidOperationException("Профиль не загружен.");
        if (string.IsNullOrWhiteSpace(DisplayName)) throw new InvalidOperationException("Имя не может быть пустым.");
        if (ExamDate is null) throw new InvalidOperationException("Выбери дату экзамена.");
        _profile.DisplayName = DisplayName.Trim(); _profile.ExamDate = ExamDate.Value.Date; _profile.DailyMinutes = DailyMinutes;
        _profile.Theme = SelectedTheme; _profile.FontScale = FontScale; _profile.AnimationsEnabled = AnimationsEnabled; _profile.HighContrast = HighContrast; _profile.ReduceMotion = ReduceMotion;
        _profile.PythonExecutablePath = PythonPath.Trim(); _profile.AiEndpoint = AiEndpoint.Trim(); _profile.AiModel = AiModel.Trim(); _profile.AiEnabled = !string.IsNullOrWhiteSpace(AiEndpoint) && !string.IsNullOrWhiteSpace(AiModel);
        await _profiles.SaveAsync(_profile);
        if (!string.IsNullOrWhiteSpace(ApiKey)) { _secrets.Save("openai-api-key", ApiKey); ApiKey = string.Empty; }
        _router.ConfigureConnected(_profile.AiEndpoint, _profile.AiModel);
        _themes.Apply(_profile.Theme, _profile.HighContrast);
        await _main.RefreshProfileAsync();
        StatusMessage = "Настройки сохранены. API-ключ, если указан, зашифрован через DPAPI и не записан в профиль.";
    }

    private async Task BackupAsync()
    {
        var path = _dialogs.SaveFile("Резервная копия SQLite", "SQLite database|*.db|All files|*.*", $"EGE80Plus-{DateTime.Now:yyyyMMdd}.db");
        if (path is null) return;
        var result = await _portability.BackupAsync(path);
        StatusMessage = "Резервная копия создана: " + result;
    }
    private async Task RestoreAsync()
    {
        var path = _dialogs.OpenFile("Восстановление SQLite", "SQLite database|*.db|All files|*.*");
        if (path is null) return;
        await _portability.RestoreAsync(path);
        StatusMessage = "Файл восстановлен. Перезапусти приложение, чтобы открыть восстановленную базу.";
    }
    private async Task ExportAsync()
    {
        var path = _dialogs.SaveFile("Экспорт обучения", "JSON|*.json|All files|*.*", "EGE80Plus-export.json");
        if (path is null) return;
        await _portability.ExportJsonAsync(path);
        StatusMessage = "Данные экспортированы в JSON: " + path;
    }
    private async Task ImportAsync()
    {
        var path = _dialogs.OpenFile("Импорт обучения", "JSON|*.json|All files|*.*");
        if (path is null) return;
        var report = await _portability.ImportJsonAsync(path);
        StatusMessage = $"Импортировано новых записей: {report.Total}. Существующие Id не дублировались.";
    }
    private async Task ImportExamAsync()
    {
        var path = _dialogs.OpenFile("Импорт экзаменационного варианта", "JSON|*.json|All files|*.*");
        if (path is null) return;
        var json = await File.ReadAllTextAsync(path);
        var imported = await _examImports.ImportAsync(_main.ProfileId, json);
        StatusMessage = $"Вариант «{imported.Title}» импортирован. Official={imported.IsOfficial}; источник: {imported.Source}. Пометка official является заявлением импортированного файла и требует ручной сверки.";
    }
    private async Task DeleteKeyAsync() { _secrets.Delete("openai-api-key"); ApiKey = string.Empty; StatusMessage = "Сохранённый API-ключ удалён."; await Task.CompletedTask; }
}
