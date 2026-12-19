using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using EgeUltra.AI;
using EgeUltra.AI.Abstractions;
using EgeUltra.AI.Local;
using EgeUltra.AI.OpenAi;
using EgeUltra.AI.Security;
using EgeUltra.App.Services;
using EgeUltra.App.ViewModels;
using EgeUltra.App.Views;
using EgeUltra.Adaptive.Placement;
using EgeUltra.Adaptive.Planning;
using EgeUltra.Adaptive.Services;
using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Exams;
using EgeUltra.Core.Learning;
using EgeUltra.Core.Models;
using EgeUltra.Core.Services;
using EgeUltra.Informatics.Algorithms;
using EgeUltra.Informatics.Content;
using EgeUltra.Informatics.Python;
using EgeUltra.Mathematics.Content;
using EgeUltra.Mathematics.Geometry;
using EgeUltra.Mathematics.Graphing;
using EgeUltra.Progression.Rewards;
using EgeUltra.Russian.Content;
using EgeUltra.Russian.Essays;
using EgeUltra.Russian.Syntax;
using EgeUltra.Storage;
using EgeUltra.Storage.Repositories;
using EgeUltra.Storage.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EgeUltra.App;

public partial class App : Application
{
    private ServiceProvider? _provider;
    private string? _smokeDirectory;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var smokeTest = e.Args.Any(argument => string.Equals(argument, "--smoke-test", StringComparison.OrdinalIgnoreCase));
        var captureVisuals = e.Args.Any(argument => string.Equals(argument, "--capture-visuals", StringComparison.OrdinalIgnoreCase));
        var diagnosticMode = smokeTest || captureVisuals;
        if (diagnosticMode)
        {
            ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown;
            DispatcherUnhandledException += (_, args) =>
            {
                WriteSmokeLog("FAIL: Dispatcher: " + args.Exception);
                args.Handled = true;
                Shutdown(-1);
            };
        }
        try
        {
            _provider = ConfigureServices(diagnosticMode, captureVisuals).BuildServiceProvider();
            await _provider.GetRequiredService<IDatabaseInitializer>().InitializeAsync();
            var profiles = _provider.GetRequiredService<ProfileService>();
            var profile = await profiles.GetOrCreateDefaultAsync();
            VisualCaptureService? capture = null;
            if (captureVisuals)
            {
                var outputDirectory = Environment.GetEnvironmentVariable("EGE80PLUS_CAPTURE_DIR");
                if (string.IsNullOrWhiteSpace(outputDirectory))
                    throw new InvalidOperationException("EGE80PLUS_CAPTURE_DIR is required for visual capture.");
                capture = new VisualCaptureService(_provider, outputDirectory);
                await capture.PrepareProfileAsync(profile);
                profile = await profiles.GetRequiredAsync(profile.Id);
            }
            var main = _provider.GetRequiredService<MainViewModel>();
            await main.InitializeAsync(profile.Id);
            var themes = _provider.GetRequiredService<ThemeService>();
            // Light is the product theme. A stored dark preference from an older build is migrated
            // once instead of being restored on launch.
            if (profile.Theme != ThemeKind.Light)
            {
                profile.Theme = ThemeKind.Light;
                await profiles.SaveAsync(profile);
            }
            themes.ApplyStartup();
            if (smokeTest) VerifyDesignSystem(themes);
            var window = new MainWindow { DataContext = main };
            MainWindow = window;
            window.Show();
            if (capture is not null)
            {
                await capture.CaptureAsync(main, window);
                WriteSmokeLog("PASS: 5 live WPF visuals rendered from the populated isolated profile.");
                window.Close();
                Shutdown(0);
                return;
            }
            if (smokeTest)
            {
                foreach (var item in main.NavigationItems)
                {
                    WriteSmokeLog($"RUNNING: {item.Key}");
                    await main.NavigateAsync(item.Key);
                    await Task.Delay(100);
                    if (main.CurrentViewModel?.HasError == true)
                        throw new InvalidOperationException($"{item.Key}: {main.CurrentViewModel.ErrorMessage}");
                    if (item.Key == "Settings") await VerifySettingsSecretClearingAsync(window);
                }
                WriteSmokeLog($"PASS: {main.NavigationItems.Count} views, DI, SQLite, themes and API-key clearing initialized.");
                window.Close();
                Shutdown(0);
            }
        }
        catch (Exception exception)
        {
            if (diagnosticMode)
            {
                WriteSmokeLog("FAIL: " + exception);
                Shutdown(-1);
            }
            else
            {
                MessageBox.Show($"Не удалось запустить EGE 80+ ULTRA:\n{exception.Message}\n\nПроверьте права на папку локальных данных и целостность SQLite.", "EGE 80+ ULTRA", MessageBoxButton.OK, MessageBoxImage.Error);
                Shutdown(-1);
            }
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _provider?.Dispose();
        if (_smokeDirectory is not null)
        {
            try { Directory.Delete(_smokeDirectory, true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        base.OnExit(e);
    }

    private static void VerifyDesignSystem(ThemeService themes)
    {
        string[] requiredResources =
        {
            "PremiumAccentBrush", "BodyText", "PrimaryButton", "Card", "NavButton", "RailNavButton",
            "TopNavButton", "SecondarySurface", "TextPrimary", "TextSecondary",
            "SearchTextBox", "ChartCard", "DialogCard", "FadeInStoryboard",
            "IconHomeGeometry", "IconSparkGeometry", "ChartGreenBrush", "ChartBlueBrush"
        };
        foreach (var key in requiredResources)
        {
            if (Application.Current.TryFindResource(key) is null)
                throw new InvalidOperationException($"Design-system resource was not found: {key}");
        }

        themes.Apply(ThemeKind.Light);
        var light = GetThemeColor("WindowBackground");
        themes.Apply(ThemeKind.Dark);
        var dark = GetThemeColor("WindowBackground");
        themes.Apply(ThemeKind.HighContrast);
        var contrast = GetThemeColor("WindowBackground");
        if (light == dark || dark == contrast || light == contrast)
            throw new InvalidOperationException("Theme switching did not change the window background brush.");
        themes.ApplyStartup();
        if (GetThemeColor("WindowBackground") != light)
            throw new InvalidOperationException("Startup theme is not the light theme.");
    }

    private static Color GetThemeColor(string key)
    {
        return (Application.Current.TryFindResource(key) as SolidColorBrush
            ?? throw new InvalidOperationException($"Theme brush was not found: {key}")).Color;
    }

    private async Task VerifySettingsSecretClearingAsync(Window window)
    {
        var view = FindVisualChild<SettingsView>(window)
            ?? throw new InvalidOperationException("Settings view was not created.");
        if (view.FindName("ApiKeyBox") is not PasswordBox box)
            throw new InvalidOperationException("Settings PasswordBox was not found.");
        if (view.DataContext is not SettingsViewModel viewModel)
            throw new InvalidOperationException("Settings ViewModel was not attached.");
        var secrets = _provider?.GetRequiredService<ISecretStore>()
            ?? throw new InvalidOperationException("Secret store was not registered.");
        const string secret = "smoke-test-secret";
        secrets.Save("openai-api-key", secret);
        box.Password = secret;
        if (viewModel.ApiKey != secret) throw new InvalidOperationException("PasswordBox did not reach the ViewModel.");

        viewModel.DeleteKeyCommand.Execute(null);
        await Task.Delay(50);
        if (viewModel.HasError) throw new InvalidOperationException("Settings key deletion: " + viewModel.ErrorMessage);
        if (box.Password.Length != 0 || viewModel.ApiKey.Length != 0)
            throw new InvalidOperationException("Deleted API key remained visible in Settings.");
        if (secrets.TryRead("openai-api-key", out _))
            throw new InvalidOperationException("Deleted API key remained in the secret store.");
    }

    private static T? FindVisualChild<T>(DependencyObject root) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is T match) return match;
            if (FindVisualChild<T>(child) is { } nested) return nested;
        }
        return null;
    }

    private static void WriteSmokeLog(string text)
    {
        var path = Environment.GetEnvironmentVariable("EGE80PLUS_SMOKE_LOG");
        if (!string.IsNullOrWhiteSpace(path)) File.WriteAllText(path, text);
    }

    private IServiceCollection ConfigureServices(bool isolated, bool captureVisuals)
    {
        var services = new ServiceCollection();
        var storage = new StorageOptions();
        if (isolated)
        {
            _smokeDirectory = Path.Combine(Path.GetTempPath(), "EGE80Plus-smoke-" + Guid.NewGuid().ToString("N"));
            storage.DatabasePath = Path.Combine(_smokeDirectory, "smoke.db");
            storage.BackupDirectory = Path.Combine(_smokeDirectory, "Backups");
        }
        services.AddSingleton(storage);
        services.AddSingleton(_ =>
        {
            var options = new DbContextOptionsBuilder<EgeDbContext>()
                .UseSqlite($"Data Source={storage.DatabasePath}")
                .EnableSensitiveDataLogging(false)
                .Options;
            return new EgeDbContext(options);
        });
        services.AddSingleton<IUnitOfWork, EfUnitOfWork>();
        services.AddSingleton<SqliteSchemaMigrator>();
        services.AddSingleton<IDatabaseInitializer, DatabaseInitializer>();
        services.AddSingleton<DataPortabilityService>();
        if (captureVisuals)
        {
            services.AddSingleton<VisualCaptureClock>();
            services.AddSingleton<IClock>(provider => provider.GetRequiredService<VisualCaptureClock>());
        }
        else services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<ProfileService>();

        services.AddSingleton<ISubjectCatalog, MathematicsCatalog>();
        services.AddSingleton<ISubjectCatalog, RussianCatalog>();
        services.AddSingleton<ISubjectCatalog, InformaticsCatalog>();
        services.AddSingleton<IContentCatalog>(provider => new CompositeContentCatalog(provider.GetServices<ISubjectCatalog>()));
        services.AddSingleton<IAnswerGrader, AnswerGrader>();
        services.AddSingleton<SuperExplainer>();
        services.AddSingleton<ErrorClassifier>();
        services.AddSingleton<PlacementEngine>();
        services.AddSingleton<TopicAccessService>();
        services.AddSingleton<ICoinService, CoinService>();
        services.AddSingleton<IShopService, ShopService>();
        services.AddSingleton<ProgressionService>();
        services.AddSingleton<IProgressionService>(provider => provider.GetRequiredService<ProgressionService>());
        services.AddSingleton<LearningOrchestrator>();
        services.AddSingleton<DiagnosticReadService>();
        services.AddSingleton<DiagnosticService>();
        services.AddSingleton<DailyPlanner>();
        services.AddSingleton<StudyCalendarService>();
        services.AddSingleton<BossEngine>();
        services.AddSingleton<ScorePredictor>();
        services.AddSingleton<DashboardService>();
        services.AddSingleton<ExamImportService>();
        services.AddSingleton<IScoreConversionProvider, InMemoryScoreConversionProvider>();
        services.AddSingleton<ExamService>();

        services.AddSingleton<ISecretStore>(_ => new DpapiSecretStore(
            isolated ? Path.Combine(_smokeDirectory!, "Secrets") : null));
        services.AddHttpClient("ege-ai");
        services.AddSingleton<LocalTutorProvider>();
        services.AddSingleton(provider => new OpenAiCompatibleTutorProvider(
            provider.GetRequiredService<IHttpClientFactory>().CreateClient("ege-ai"),
            provider.GetRequiredService<ISecretStore>(),
            provider.GetRequiredService<IContentCatalog>()));
        services.AddSingleton<TutorRouter>();

        services.AddSingleton<PythonSafetyAnalyzer>();
        services.AddSingleton<PythonCodeRunner>();
        services.AddSingleton<NumberSystemConverter>();
        services.AddSingleton<TruthTableGenerator>();
        services.AddSingleton<GraphAlgorithms>();
        services.AddSingleton<AlgorithmVisualizer>();
        services.AddSingleton<FunctionGraphCalculator>();
        services.AddSingleton<SolidGeometryCalculator>();
        services.AddSingleton<EssayAnalysisService>();
        services.AddSingleton<SyntaxAnalyzer>();
        services.AddSingleton<ThemeService>();
        services.AddSingleton<IFileDialogService, FileDialogService>();

        services.AddSingleton<MainViewModel>();
        services.AddSingleton<INavigationService>(provider => provider.GetRequiredService<MainViewModel>());
        services.AddTransient<DashboardViewModel>();
        services.AddTransient<DailyPlanViewModel>();
        services.AddTransient<DiagnosticViewModel>();
        services.AddTransient<LessonViewModel>();
        services.AddTransient<SkillTreeViewModel>();
        services.AddTransient<ErrorBookViewModel>();
        services.AddTransient<BossViewModel>();
        services.AddTransient<ExamViewModel>();
        services.AddTransient<ProgressViewModel>();
        services.AddTransient<ShopViewModel>();
        services.AddTransient<CodeLabViewModel>();
        services.AddTransient<MathLabViewModel>();
        services.AddTransient<EssayViewModel>();
        services.AddTransient<CalendarViewModel>();
        services.AddTransient<AiTutorViewModel>();
        services.AddTransient<SettingsViewModel>();
        return services;
    }
}
