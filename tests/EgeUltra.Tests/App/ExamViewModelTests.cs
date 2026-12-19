using EgeUltra.App.ViewModels;
using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Exams;
using EgeUltra.Core.Models;
using EgeUltra.Core.Services;
using EgeUltra.Storage.Services;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EgeUltra.Tests.App;

public sealed class ExamViewModelTests
{
    [Fact]
    public async Task NavigationTracksAnswersAndVariantYearComesFromViewModel()
    {
        await using var fixture = new SqliteTestFixture();
        await fixture.InitializeAsync();
        using var provider = CreateProvider(fixture);
        var exams = CreateExams(fixture);
        using var viewModel = CreateViewModel(fixture, provider, exams);
        viewModel.VariantYear = 2032;

        await viewModel.StartAsync();

        Assert.Equal(2032, viewModel.Session!.Variant.Material.Year);
        Assert.False(viewModel.StartCommand.CanExecute(null));
        Assert.False(viewModel.PreviousCommand.CanExecute(null));
        Assert.Equal(viewModel.Questions.Count, viewModel.QuestionItems.Count);
        Assert.True(viewModel.QuestionItems[0].IsCurrent);
        var first = viewModel.CurrentTask!;
        viewModel.Answer = first.CorrectAnswer;
        await viewModel.SaveCurrentAsync();
        Assert.True(viewModel.QuestionItems[0].IsAnswered);
        Assert.Equal(1, viewModel.AnsweredCount);

        await viewModel.NextAsync();

        Assert.Equal(1, viewModel.Session!.CurrentIndex);
        Assert.True(viewModel.QuestionItems[1].IsCurrent);
        Assert.True(viewModel.PreviousCommand.CanExecute(null));
        Assert.Equal(string.Empty, viewModel.Answer);
        await viewModel.PreviousAsync();
        Assert.Equal(first.CorrectAnswer, viewModel.Answer);
        var attempt = await fixture.UnitOfWork.Repository<ExamAttempt>().GetByIdAsync(viewModel.Session!.AttemptId);
        Assert.Equal(2032, attempt!.MaterialYear);
    }

    [Fact]
    public async Task ManualAndTimerCompletionCannotFinishTheSameAttemptTwice()
    {
        await using var fixture = new SqliteTestFixture();
        await fixture.InitializeAsync();
        using var provider = CreateProvider(fixture);
        var exams = CreateExams(fixture);
        using var viewModel = CreateViewModel(fixture, provider, exams);
        var session = await exams.StartAsync(fixture.Profile.Id, CreateShortVariant(exams));
        await viewModel.OnNavigatedAsync(session);
        fixture.Clock.Advance(TimeSpan.FromSeconds(2));

        var manual = viewModel.FinishAsync();
        var timer = viewModel.TickAsync();
        await Task.WhenAll(manual, timer);

        Assert.True(session.IsCompleted);
        Assert.NotNull(viewModel.Result);
        Assert.Single(await fixture.UnitOfWork.Repository<ExamAttempt>().GetAllAsync());
        var completed = viewModel.Result;
        await viewModel.FinishAsync();
        Assert.Same(completed, viewModel.Result);
    }

    [Fact]
    public async Task ExpiredTimerFinishesAndPreservesAuthoredScoreWarning()
    {
        await using var fixture = new SqliteTestFixture();
        await fixture.InitializeAsync();
        using var provider = CreateProvider(fixture);
        var exams = CreateExams(fixture);
        using var viewModel = CreateViewModel(fixture, provider, exams);
        var session = await exams.StartAsync(fixture.Profile.Id, CreateShortVariant(exams));
        await viewModel.OnNavigatedAsync(session);
        Assert.Equal("00:01", viewModel.TimerText);
        fixture.Clock.Advance(TimeSpan.FromSeconds(2));

        await viewModel.TickAsync();

        Assert.True(session.IsCompleted);
        Assert.Equal(0, viewModel.RemainingSeconds);
        Assert.Equal("00:00", viewModel.TimerText);
        Assert.NotNull(viewModel.Result);
        var review = Assert.Single(viewModel.Result!.Questions);
        Assert.False(string.IsNullOrWhiteSpace(review.Prompt));
        Assert.False(string.IsNullOrWhiteSpace(review.CorrectAnswer));
        Assert.False(string.IsNullOrWhiteSpace(review.Explanation));
        Assert.NotEmpty(review.SolutionSteps);
        Assert.Null(viewModel.Result!.TestScore);
        Assert.Contains("не официальная", viewModel.Result.Warning, StringComparison.OrdinalIgnoreCase);
        Assert.False(viewModel.HasActiveSession);
        Assert.True(viewModel.ResetCommand.CanExecute(null));
    }

    private static ExamService CreateExams(SqliteTestFixture fixture) => new(fixture.Catalog, new AnswerGrader(), fixture.UnitOfWork,
        fixture.Clock, new InMemoryScoreConversionProvider(), new ExamImportService(fixture.UnitOfWork));

    private static ExamVariant CreateShortVariant(ExamService exams)
    {
        var source = exams.CreateTrainingVariant(SubjectId.Mathematics, 2026);
        return new ExamVariant
        {
            Id = source.Id + "-short", Title = source.Title, SubjectId = source.SubjectId,
            Material = source.Material, Tasks = source.Tasks.Take(1).ToArray(), TimeLimitSeconds = 1
        };
    }

    private static ServiceProvider CreateProvider(SqliteTestFixture fixture)
    {
        var services = new ServiceCollection();
        services.AddSingleton(fixture.UnitOfWork);
        services.AddSingleton(new ProfileService(fixture.UnitOfWork));
        services.AddSingleton<IShopService>(new ShopService(fixture.Context, fixture.Clock));
        services.AddSingleton<MainViewModel>();
        return services.BuildServiceProvider();
    }

    private static ExamViewModel CreateViewModel(SqliteTestFixture fixture, ServiceProvider provider, ExamService exams)
    {
        var main = provider.GetRequiredService<MainViewModel>();
        typeof(MainViewModel).GetProperty(nameof(MainViewModel.ProfileId))!.GetSetMethod(true)!
            .Invoke(main, new object[] { fixture.Profile.Id });
        return new ExamViewModel(exams, fixture.UnitOfWork, main, fixture.Clock);
    }
}
