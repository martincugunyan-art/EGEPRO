using System.IO;
using EgeUltra.Core.Models;
using EgeUltra.Storage.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EgeUltra.Tests.Storage;

public sealed class StorageTests
{
    [Fact]
    public async Task SqlitePersistsAcrossContextsAndMigrates()
    {
        await using var fixture = new SqliteTestFixture();
        await fixture.InitializeAsync();
        await fixture.UnitOfWork.Repository<TaskAttempt>().AddAsync(new TaskAttempt { ProfileId = fixture.Profile.Id, TaskId = "math-arithmetic-1", TopicId = "math-arithmetic", SubjectId = SubjectId.Mathematics, IsCorrect = true });
        await fixture.UnitOfWork.SaveChangesAsync();
        Assert.Equal(3, await new SqliteSchemaMigrator(fixture.Context).GetCurrentVersionAsync());
        var count = await fixture.Context.TaskAttempts.CountAsync();
        Assert.Equal(1, count);
    }

    [Fact]
    public async Task JsonImportMergesAnExistingWalletFromItsLedger()
    {
        await using var source = new SqliteTestFixture();
        await source.InitializeAsync();
        await new CoinService(source.Context, source.Clock).AwardAsync(source.Profile.Id, "task", "source", 10, 40);
        var json = Path.Combine(source.Options.BackupDirectory, "wallet.json");
        await new DataPortabilityService(source.Context, source.Options).ExportJsonAsync(json);

        await using var target = new SqliteTestFixture();
        await target.InitializeAsync();
        target.Context.Profiles.Remove(target.Profile);
        await target.Context.Profiles.AddAsync(new UserProfile { Id = source.Profile.Id, DisplayName = "Общий профиль" });
        await target.Context.SaveChangesAsync();
        await new CoinService(target.Context, target.Clock).AwardAsync(source.Profile.Id, "task", "target", 5, 40);

        await new DataPortabilityService(target.Context, target.Options).ImportJsonAsync(json);

        Assert.Equal(15, await target.Context.Wallets.Where(wallet => wallet.ProfileId == source.Profile.Id).Select(wallet => wallet.Coins).SingleAsync());
        Assert.Equal(2, await target.Context.CoinTransactions.CountAsync(transaction => transaction.ProfileId == source.Profile.Id));
    }

    [Fact]
    public async Task BackupAndJsonRoundTripPreserveLearningData()
    {
        await using var source = new SqliteTestFixture();
        await source.InitializeAsync();
        await source.UnitOfWork.Repository<TaskAttempt>().AddAsync(new TaskAttempt { ProfileId = source.Profile.Id, TaskId = "math-arithmetic-1", TopicId = "math-arithmetic", SubjectId = SubjectId.Mathematics, IsCorrect = true, Answer = "18" });
        await source.UnitOfWork.SaveChangesAsync();
        await new CoinService(source.Context, source.Clock).AwardAsync(source.Profile.Id, "task", "portability", 10, 40);
        var portability = new DataPortabilityService(source.Context, source.Options);
        var backup = await portability.BackupAsync();
        Assert.True(File.Exists(backup));
        var json = Path.Combine(Path.GetDirectoryName(backup)!, "export.json");
        await portability.ExportJsonAsync(json);

        await using var target = new SqliteTestFixture();
        await target.InitializeAsync();
        var targetPortability = new DataPortabilityService(target.Context, target.Options);
        var report = await targetPortability.ImportJsonAsync(json);
        Assert.True(report.Total > 0);
        Assert.Contains(target.Context.TaskAttempts, attempt => attempt.Answer == "18");
        Assert.Equal(10, await target.Context.Wallets.Where(wallet => wallet.ProfileId == source.Profile.Id).Select(wallet => wallet.Coins).SingleAsync());
        Assert.Equal(1, await target.Context.CoinTransactions.CountAsync());
    }
}
