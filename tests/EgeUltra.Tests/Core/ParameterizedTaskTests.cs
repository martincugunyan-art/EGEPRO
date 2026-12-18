using EgeUltra.Core.Content;
using EgeUltra.Core.Models;
using EgeUltra.Core.Services;
using Xunit;

namespace EgeUltra.Tests.Core;

public sealed class ParameterizedTaskTests
{
    [Fact]
    public void GeneratedVariantsAreFiniteDeterministicAndCoverFiveLevels()
    {
        using var fixture = new SqliteTestFixture();
        var generator = new ParameterizedTaskGenerator();
        var generatedCount = 0;
        foreach (var subject in fixture.Catalog.Subjects)
        {
            var supported = subject.Topics.Where(topic => ParameterizedTaskGenerator.Supports(topic.Id)).ToArray();
            var generated = subject.Tasks.Where(IsGenerated).ToArray();
            Assert.Equal(supported.Length * 5 * ParameterizedTaskGenerator.VariantsPerLevel, generated.Length);
            generatedCount += generated.Length;
            foreach (var topic in supported)
            {
                var first = generator.Generate(topic, subject.Material);
                var second = generator.Generate(topic, subject.Material);
                Assert.Equal(5 * ParameterizedTaskGenerator.VariantsPerLevel, first.Count);
                Assert.Equal(5, first.Select(task => task.Difficulty).Distinct().Count());
                Assert.Equal(first.Count, first.Select(task => task.Id).Distinct(StringComparer.Ordinal).Count());
                Assert.Equal(first.Select(task => task.Id).ToArray(), second.Select(task => task.Id).ToArray());
                Assert.Equal(first.Select(task => task.Prompt).ToArray(), second.Select(task => task.Prompt).ToArray());
                Assert.All(first, task =>
                {
                    Assert.Equal(subject.Material, task.Metadata);
                    Assert.False(task.Metadata.IsOfficial);
                    Assert.False(string.IsNullOrWhiteSpace(task.Metadata.Source));
                    Assert.False(string.IsNullOrWhiteSpace(task.Metadata.SpecificationVersion));
                });
            }
        }
        Assert.Equal(60, generatedCount);
    }

    [Fact]
    public void EveryGeneratedCorrectAnswerPassesTheRealGrader()
    {
        using var fixture = new SqliteTestFixture();
        var grader = new AnswerGrader();
        var generated = fixture.Catalog.Subjects.SelectMany(subject => subject.Tasks)
            .Where(IsGenerated).ToArray();
        Assert.Equal(60, generated.Length);
        foreach (var task in generated)
        {
            var result = grader.Grade(task, task.CorrectAnswer);
            Assert.True(result.IsCorrect, $"{task.Id}: {result.Feedback}; answer={task.CorrectAnswer}");
            Assert.False(result.RequiresHumanReview);
        }
    }

    private static bool IsGenerated(LearningTask task) =>
        task.Id.Contains("-g1-d", StringComparison.Ordinal) || task.Id.Contains("-g2-d", StringComparison.Ordinal);
}
