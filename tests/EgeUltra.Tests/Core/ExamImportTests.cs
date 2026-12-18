using System.IO;
using System.Text.Json;
using EgeUltra.Core.Exams;
using EgeUltra.Core.Models;
using Xunit;

namespace EgeUltra.Tests.Core;

public sealed class ExamImportTests
{
    [Fact]
    public async Task ImportValidatesMetadataAndLoadsVariant()
    {
        await using var fixture = new SqliteTestFixture();
        await fixture.InitializeAsync();
        var document = new ExamVariantImportDocument
        {
            VariantKey = "demo-2026", Title = "Пользовательский демо-вариант", SubjectId = SubjectId.Informatics,
            MaterialYear = 2026, Source = "Локальный файл пользователя", SpecificationVersion = "user-supplied-v1", IsOfficial = false,
            Tasks = new List<ImportedTask> { new() { Id = "q1", TopicId = "info-binary", Prompt = "2+2?", CorrectAnswer = "4", AnswerKind = AnswerKind.Number } }
        };
        var service = new ExamImportService(fixture.UnitOfWork);
        var json = JsonSerializer.Serialize(document);
        await service.ImportAsync(fixture.Profile.Id, json);
        var variant = await service.GetVariantAsync(fixture.Profile.Id, "demo-2026");
        Assert.NotNull(variant);
        Assert.False(variant!.IsOfficial);
        Assert.Equal("4", variant.Tasks[0].CorrectAnswer);
        Assert.Equal(2026, variant.Tasks[0].Metadata.Year);
        Assert.Equal("Локальный файл пользователя", variant.Tasks[0].Metadata.Source);
        Assert.Equal("user-supplied-v1", variant.Tasks[0].Metadata.SpecificationVersion);
        Assert.False(variant.Tasks[0].Metadata.IsOfficial);
    }

    [Fact]
    public async Task ImportRejectsAnonymousOfficialClaim()
    {
        await using var fixture = new SqliteTestFixture();
        await fixture.InitializeAsync();
        var service = new ExamImportService(fixture.UnitOfWork);
        var document = new ExamVariantImportDocument { VariantKey = "bad", Title = "Bad", SubjectId = SubjectId.Russian, MaterialYear = 2026, IsOfficial = true, Tasks = new List<ImportedTask> { new() { Id = "q", TopicId = "t", Prompt = "p", CorrectAnswer = "a" } } };
        await Assert.ThrowsAsync<InvalidDataException>(() => service.ImportAsync(fixture.Profile.Id, JsonSerializer.Serialize(document)));
    }
}
