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
        Assert.Equal(2, await new SqliteSchemaMigrator(fixture.Context).GetCurrentVersionAsync());
        var count = await fixture.Context.TaskAttempts.CountAsync();
        Assert.Equal(1, count);
    }

    [Fact]
    public async Task BackupAndJsonRoundTripPreserveLearningData()
    {
        await using var source = new SqliteTestFixture();
        await source.InitializeAsync();
        await source.UnitOfWork.Repository<TaskAttempt>().AddAsync(new TaskAttempt { ProfileId = source.Profile.Id, TaskId = "math-arithmetic-1", TopicId = "math-arithmetic", SubjectId = SubjectId.Mathematics, IsCorrect = true, Answer = "18" });
        await source.UnitOfWork.SaveChangesAsync();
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
    }
}
