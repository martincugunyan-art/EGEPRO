using System.IO;
using EgeUltra.Adaptive.Placement;
using EgeUltra.Adaptive.Services;
using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Learning;
using EgeUltra.Core.Models;
using EgeUltra.Core.Services;
using EgeUltra.Informatics.Content;
using EgeUltra.Mathematics.Content;
using EgeUltra.Progression.Rewards;
using EgeUltra.Russian.Content;
using EgeUltra.Storage;
using EgeUltra.Storage.Repositories;
using EgeUltra.Storage.Services;
using Microsoft.EntityFrameworkCore;

namespace EgeUltra.Tests;

public sealed class TestClock : IClock
{
    public TestClock(DateTime? utcNow = null) => UtcNow = utcNow ?? new DateTime(2026, 1, 15, 12, 0, 0, DateTimeKind.Utc);
    public DateTime UtcNow { get; set; }
    public DateOnly Today => DateOnly.FromDateTime(UtcNow);
    public void Advance(TimeSpan duration) => UtcNow += duration;
}

public sealed class SqliteTestFixture : IAsyncDisposable, IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "EGE80Plus-tests-" + Guid.NewGuid().ToString("N"));
    public SqliteTestFixture()
    {
        Directory.CreateDirectory(_directory);
        Options = new StorageOptions { DatabasePath = Path.Combine(_directory, "test.db"), BackupDirectory = Path.Combine(_directory, "backups") };
        var options = new DbContextOptionsBuilder<EgeDbContext>().UseSqlite($"Data Source={Options.DatabasePath}").Options;
        Context = new EgeDbContext(options);
        UnitOfWork = new EfUnitOfWork(Context);
        Catalog = new CompositeContentCatalog(new ISubjectCatalog[] { new MathematicsCatalog(), new RussianCatalog(), new InformaticsCatalog() });
        Clock = new TestClock();
    }

    public StorageOptions Options { get; }
    public EgeDbContext Context { get; }
    public IUnitOfWork UnitOfWork { get; }
    public IContentCatalog Catalog { get; }
    public TestClock Clock { get; }
    public UserProfile Profile { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await new DatabaseInitializer(Context, Options, new SqliteSchemaMigrator(Context)).InitializeAsync();
        Profile = new UserProfile { DisplayName = "Тест", ExamDate = Clock.UtcNow.Date.AddDays(120), DailyMinutes = 60, MaterialYear = 2026 };
        await UnitOfWork.Repository<UserProfile>().AddAsync(Profile);
        await UnitOfWork.SaveChangesAsync();
    }

    public LearningOrchestrator CreateOrchestrator()
    {
        var progression = new ProgressionService(UnitOfWork, new CoinService(Context, Clock), Clock);
        return new LearningOrchestrator(UnitOfWork, Catalog, new AnswerGrader(), progression, Clock, new ErrorClassifier(), new PlacementEngine());
    }

    public async ValueTask DisposeAsync()
    {
        await Context.DisposeAsync();
        DisposeDirectory();
    }

    public void Dispose()
    {
        Context.Dispose();
        DisposeDirectory();
    }

    private void DisposeDirectory()
    {
        try { Directory.Delete(_directory, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}
