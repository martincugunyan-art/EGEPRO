using EgeUltra.Adaptive.Placement;
using EgeUltra.Adaptive.Services;
using EgeUltra.App.ViewModels;
using EgeUltra.Core.Learning;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EgeUltra.Tests.App;

public sealed class LessonViewModelTests
{
    [Fact]
    public async Task MainProgramLessonExcludesFoundationButSavedErrorRemainsReviewable()
    {
        await using var fixture = new SqliteTestFixture();
        await fixture.InitializeAsync();
        using var provider = new ServiceCollection().BuildServiceProvider();
        var viewModel = CreateViewModel(fixture, provider);
        var advancedTopic = fixture.Catalog.FindTopic("math-text-problems")!;

        await viewModel.SelectTopicAsync(advancedTopic, allowLocked: true);

        Assert.NotNull(viewModel.CurrentTask);
        Assert.True(viewModel.CurrentTask!.IsMainProgram);
        Assert.NotEmpty(viewModel.GetLessonTasks(advancedTopic.Id));
        Assert.All(viewModel.GetLessonTasks(advancedTopic.Id), task => Assert.True(task.IsMainProgram));
        Assert.Equal(viewModel.CurrentTask.Id, viewModel.Explanation!.PracticeTask!.Id);

        var arithmeticTopic = fixture.Catalog.FindTopic("math-arithmetic")!;
        await viewModel.SelectTopicAsync(arithmeticTopic, allowLocked: true);
        Assert.Null(viewModel.CurrentTask);
        Assert.Contains("основной программе", viewModel.Feedback, StringComparison.OrdinalIgnoreCase);

        await viewModel.SelectTopicAsync(arithmeticTopic, "math-arithmetic-1", allowLocked: true);
        Assert.Equal("math-arithmetic-1", viewModel.CurrentTask!.Id);
        Assert.Contains("повторение сохранённой ошибки", viewModel.StatusMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task TeachModeBlocksNextAndSimilarTaskUntilCurrentIsSolved()
    {
        await using var fixture = new SqliteTestFixture();
        await fixture.InitializeAsync();
        using var provider = new ServiceCollection().BuildServiceProvider();
        var viewModel = CreateViewModel(fixture, provider);
        var topic = fixture.Catalog.FindTopic("math-text-problems")!;
        await viewModel.SelectTopicAsync(topic, allowLocked: true);
        var original = viewModel.CurrentTask!.Id;

        await viewModel.NextTaskAsync();
        Assert.Equal(original, viewModel.CurrentTask!.Id);
        await viewModel.SimilarTaskAsync();
        Assert.Equal(original, viewModel.CurrentTask!.Id);
        Assert.Contains("Сначала реши", viewModel.Feedback, StringComparison.Ordinal);

        viewModel.TeachUntilSolved = false;
        await viewModel.SimilarTaskAsync();
        Assert.NotEqual(original, viewModel.CurrentTask!.Id);
    }

    private static LessonViewModel CreateViewModel(SqliteTestFixture fixture, ServiceProvider provider)
    {
        var main = new MainViewModel(provider);
        typeof(MainViewModel).GetProperty(nameof(MainViewModel.ProfileId))!.GetSetMethod(true)!
            .Invoke(main, new object[] { fixture.Profile.Id });
        return new LessonViewModel(fixture.Catalog, new SuperExplainer(fixture.Catalog), fixture.CreateOrchestrator(),
            fixture.UnitOfWork, new TopicAccessService(fixture.Catalog, new PlacementEngine()), main, main);
    }
}
