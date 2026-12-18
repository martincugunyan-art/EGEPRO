using EgeUltra.Core.Exams;
using EgeUltra.Core.Models;
using EgeUltra.Core.Services;
using Xunit;

namespace EgeUltra.Tests.Core;

public sealed class MainProgramTests
{
    [Fact]
    public void AuthoredMainProgramHasAdvancedDetailedModulesForEverySubject()
    {
        using var fixture = new SqliteTestFixture();
        var authored = fixture.Catalog.Subjects.SelectMany(subject => subject.Tasks)
            .Where(task => task.Id.Contains("-main-", StringComparison.Ordinal)).ToArray();

        Assert.Equal(36, authored.Length);
        foreach (var subject in fixture.Catalog.Subjects)
        {
            var tasks = authored.Where(task => task.SubjectId == subject.Subject.Id).ToArray();
            Assert.Equal(12, tasks.Length);
            Assert.Equal(10, tasks.Count(task => !task.RequiresHumanReview));
            Assert.Equal(2, tasks.Count(task => task.RequiresHumanReview));
        }
        Assert.All(authored, task =>
        {
            Assert.True(task.IsMainProgram, task.Id);
            Assert.True(task.Difficulty is Difficulty.Advanced or Difficulty.Exam, task.Id);
            Assert.True(task.Prompt.Length >= 80, task.Id);
            Assert.True(task.SolutionSteps.Count >= 4, task.Id);
            Assert.True(task.EstimatedSeconds >= 300, task.Id);
            Assert.True(task.ScoreWeight >= 3, task.Id);
            Assert.False(string.IsNullOrWhiteSpace(task.Hint), task.Id);
            Assert.True(task.Explanation.Length >= 40, task.Id);
        });
    }

    [Fact]
    public void MainProgramFilterExcludesFoundationAndKeepsItAvailableForDiagnostics()
    {
        using var fixture = new SqliteTestFixture();
        var arithmetic = fixture.Catalog.GetTasks("math-arithmetic");
        Assert.NotEmpty(arithmetic);
        Assert.Empty(fixture.Catalog.GetMainProgramTasks("math-arithmetic"));
        Assert.All(arithmetic, task => Assert.False(task.IsMainProgram));
        Assert.All(arithmetic.Where(task => task.Id.Contains("-g", StringComparison.Ordinal)), task => Assert.True(task.IsGenerated));
        Assert.False(fixture.Catalog.FindTask("math-arithmetic-1")!.IsMainProgram);
        Assert.False(fixture.Catalog.FindTask("rus-paronyms-g1-d4")!.IsMainProgram);

        var allMain = fixture.Catalog.Subjects.SelectMany(subject => subject.MainProgramTasks).ToArray();
        Assert.Contains(allMain, task => task.Id.Contains("-g", StringComparison.Ordinal));
        Assert.All(allMain, task =>
        {
            Assert.True(task.Difficulty is Difficulty.Advanced or Difficulty.Exam, task.Id);
            Assert.True(task.SolutionSteps.Count >= 3, task.Id);
            Assert.True(task.EstimatedSeconds >= 180, task.Id);
            Assert.True(task.ScoreWeight >= 2, task.Id);
        });
    }

    [Fact]
    public void TrainingVariantsAreFullAdvancedAndEveryAutomaticAnswerPassesRealGrader()
    {
        using var fixture = new SqliteTestFixture();
        var service = new ExamService(fixture.Catalog, new AnswerGrader(), fixture.UnitOfWork, fixture.Clock,
            new InMemoryScoreConversionProvider(), new ExamImportService(fixture.UnitOfWork));
        var grader = new AnswerGrader();

        foreach (var subjectId in Enum.GetValues<SubjectId>())
        {
            for (var number = 1; number <= 3; number++)
            {
                var variant = service.CreateTrainingVariant(subjectId, 2026, number);
                Assert.Equal(12, variant.Tasks.Count);
                Assert.Equal(12, variant.Tasks.Select(task => task.Id).Distinct().Count());
                Assert.Equal(10, variant.Tasks.Count(task => !task.RequiresHumanReview));
                Assert.Equal(2, variant.Tasks.Count(task => task.RequiresHumanReview));
                var availableGenerated = fixture.Catalog.GetSubject(subjectId).MainProgramTasks
                    .Count(task => task.IsGenerated && !task.RequiresHumanReview);
                Assert.Equal(Math.Min(2, availableGenerated), variant.Tasks.Count(task => task.IsGenerated));
                Assert.All(variant.Tasks, task => Assert.True(task.IsMainProgram, task.Id));
                foreach (var task in variant.Tasks.Where(task => !task.RequiresHumanReview))
                    Assert.True(grader.Grade(task, task.CorrectAnswer).IsCorrect, task.Id);
            }
        }

        var mathematics = service.CreateTrainingVariant(SubjectId.Mathematics, 2026);
        Assert.Contains(mathematics.Tasks, task => task.Id.Contains("-g", StringComparison.Ordinal));
    }
}
