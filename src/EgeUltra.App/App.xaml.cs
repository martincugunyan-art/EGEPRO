using System.Net.Http;
using System.Windows;
using EgeUltra.AI;
using EgeUltra.AI.Abstractions;
using EgeUltra.AI.Local;
using EgeUltra.AI.OpenAi;
using EgeUltra.AI.Security;
using EgeUltra.App.Services;
using EgeUltra.App.ViewModels;
using EgeUltra.Adaptive.Placement;
using EgeUltra.Adaptive.Planning;
using EgeUltra.Adaptive.Services;
using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Exams;
using EgeUltra.Core.Learning;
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

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            _provider = ConfigureServices().BuildServiceProvider();
            await _provider.GetRequiredService<IDatabaseInitializer>().InitializeAsync();
            var profile = await _provider.GetRequiredService<ProfileService>().GetOrCreateDefaultAsync();
            var main = _provider.GetRequiredService<MainViewModel>();
            await main.InitializeAsync(profile.Id);
            _provider.GetRequiredService<ThemeService>().Apply(profile.Theme, profile.HighContrast);
            MainWindow = new MainWindow { DataContext = main };
            MainWindow.Show();
        }
        catch (Exception exception)
        {
            MessageBox.Show($"Не удалось запустить EGE 80+ ULTRA:\n{exception.Message}\n\nПроверьте права на папку локальных данных и целостность SQLite.", "EGE 80+ ULTRA", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(-1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _provider?.Dispose();
        base.OnExit(e);
    }

    private static IServiceCollection ConfigureServices()
    {
        var services = new ServiceCollection();
        var storage = new StorageOptions();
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
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<ProfileService>();

        services.AddSingleton<ISubjectCatalog, MathematicsCatalog>();
        services.AddSingleton<ISubjectCatalog, RussianCatalog>();
        services.AddSingleton<ISubjectCatalog, InformaticsCatalog>();
        services.AddSingleton<IContentCatalog>(provider => new CompositeContentCatalog(provider.GetServices<ISubjectCatalog>()));
        services.AddSingleton<IAnswerGrader, AnswerGrader>();
        services.AddSingleton<SuperExplainer>();
        services.AddSingleton<ErrorClassifier>();
        services.AddSingleton<PlacementEngine>();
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

        services.AddSingleton<ISecretStore, DpapiSecretStore>();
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
        services.AddTransient<CodeLabViewModel>();
        services.AddTransient<MathLabViewModel>();
        services.AddTransient<EssayViewModel>();
        services.AddTransient<CalendarViewModel>();
        services.AddTransient<AiTutorViewModel>();
        services.AddTransient<SettingsViewModel>();
        return services;
    }
}
