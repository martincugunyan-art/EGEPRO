using EgeUltra.Adaptive.Planning;
using EgeUltra.Adaptive.Placement;
using EgeUltra.Adaptive.Services;
using EgeUltra.Core.Exams;
using EgeUltra.Core.Models;
using EgeUltra.Core.Services;
using EgeUltra.Progression.Rewards;
using Xunit;

namespace EgeUltra.Tests.Core;

public sealed class LearningFlowTests
{
    [Fact]
    public void CatalogsContainConnectedCurriculumAndValidBosses()
    {
        using var fixture = new SqliteTestFixture();
        Assert.Equal(3, fixture.Catalog.Subjects.Count);
        Assert.True(fixture.Catalog.Subjects.Sum(subject => subject.Topics.Count) >= 60);
        Assert.True(fixture.Catalog.Subjects.Sum(subject => subject.Tasks.Count) >= 100);
        foreach (var subject in fixture.Catalog.Subjects)
        {
            Assert.All(subject.Bosses, boss => Assert.InRange(boss.TaskIds.Count, 5, 10));
            Assert.All(subject.Topics, topic => Assert.All(topic.PrerequisiteIds, id => Assert.NotNull(fixture.Catalog.FindTopic(id))));
        }
    }

    [Fact]
    public void GraderHandlesNumbersTextAndMultipleAnswers()
    {
        using var fixture = new SqliteTestFixture();
        var grader = new AnswerGrader();
        var number = fixture.Catalog.FindTask("math-arithmetic-1")!;
        Assert.True(grader.Grade(number, " 18 ").IsCorrect);
        Assert.False(grader.Grade(number, "17").IsCorrect);
        var fraction = fixture.Catalog.FindTask("math-calculation-2")!;
        Assert.True(grader.Grade(fraction, "0,8").IsCorrect);
        var roots = fixture.Catalog.FindTask("math-equations-2")!;
        Assert.True(grader.Grade(roots, "3; -3").IsCorrect);
    }

    [Fact]
    public async Task CorrectAnswerPersistsProgressXpAndPreventsEasyFarming()
    {
        await using var fixture = new SqliteTestFixture();
        await fixture.InitializeAsync();
        var orchestrator = fixture.CreateOrchestrator();
        var first = await orchestrator.SubmitAnswerAsync(fixture.Profile.Id, "math-arithmetic-1", "18", 20, 0);
        Assert.True(first.Grade.IsCorrect);
        Assert.True(first.AwardedXp > 0);
        var second = await orchestrator.SubmitAnswerAsync(fixture.Profile.Id, "math-arithmetic-1", "18", 20, 0);
        Assert.Equal(0, second.AwardedXp);
        var attempts = await fixture.UnitOfWork.Repository<TaskAttempt>().GetAllAsync();
        Assert.Equal(2, attempts.Count);
        var progress = await fixture.UnitOfWork.Repository<TopicProgress>().GetAllAsync();
        Assert.Equal(2, progress.Single().Attempts);
        Assert.True(progress.Single().CorrectAttempts == 2);
    }

    [Fact]
    public async Task WrongAnswerCreatesErrorAndSpacedReviewCanResolveIt()
    {
        await using var fixture = new SqliteTestFixture();
        await fixture.InitializeAsync();
        var orchestrator = fixture.CreateOrchestrator();
        await orchestrator.SubmitAnswerAsync(fixture.Profile.Id, "math-arithmetic-1", "17", 200, 0);
        var error = (await fixture.UnitOfWork.Repository<ErrorEntry>().GetAllAsync()).Single();
        Assert.Equal(ErrorStatus.NeedsReview, error.Status);
        Assert.Equal(1, error.MistakeCount);
        Assert.NotNull(error.NextReviewUtc);
        await orchestrator.SubmitAnswerAsync(fixture.Profile.Id, "math-arithmetic-1", "18", 30, 0);
        error = (await fixture.UnitOfWork.Repository<ErrorEntry>().GetAllAsync()).Single();
        Assert.Equal(1, error.ConsecutiveCorrect);
        Assert.Equal(ErrorStatus.Improving, error.Status);
        await orchestrator.SubmitAnswerAsync(fixture.Profile.Id, "math-arithmetic-1", "18", 30, 0);
        error = (await fixture.UnitOfWork.Repository<ErrorEntry>().GetAllAsync()).Single();
        Assert.Equal(ErrorStatus.Resolved, error.Status);
        Assert.Null(error.NextReviewUtc);
    }

    [Fact]
    public async Task ExtendedResponseIsSavedForReviewWithoutAutomaticRewards()
    {
        await using var fixture = new SqliteTestFixture();
        await fixture.InitializeAsync();
        var orchestrator = fixture.CreateOrchestrator();
        var task = fixture.Catalog.FindTask("math-extended-1")!;
        const string answer = "По теореме Пифагора c=10; площадь S=6*8/2=24.";

        var result = await orchestrator.SubmitAnswerAsync(fixture.Profile.Id, task.Id, answer, 30, 0);

        Assert.True(result.RequiresHumanReview);
        Assert.False(result.Grade.IsCorrect);
        Assert.Equal(0, result.AwardedXp);
        Assert.Equal(0, result.TotalXp);
        Assert.Equal(0, result.Mastery);
        Assert.Null(result.ErrorEntry);
        var attempt = Assert.Single(await fixture.UnitOfWork.Repository<TaskAttempt>().GetAllAsync());
        Assert.Equal(answer, attempt.Answer);
        Assert.True(attempt.RequiresHumanReview);
        Assert.False(attempt.IsCorrect);
        Assert.Equal(0, attempt.XpAwarded);
        Assert.Empty(await fixture.UnitOfWork.Repository<ErrorEntry>().GetAllAsync());
        Assert.Empty(await fixture.UnitOfWork.Repository<TopicProgress>().GetAllAsync());
    }

    [Fact]
    public async Task ErrorReviewRejectsAnotherProfile()
    {
        await using var fixture = new SqliteTestFixture();
        await fixture.InitializeAsync();
        var orchestrator = fixture.CreateOrchestrator();
        await orchestrator.SubmitAnswerAsync(fixture.Profile.Id, "math-arithmetic-1", "17", 30, 0);
        var error = Assert.Single(await fixture.UnitOfWork.Repository<ErrorEntry>().GetAllAsync());
        var otherProfile = new UserProfile { DisplayName = "Другой профиль" };
        await fixture.UnitOfWork.Repository<UserProfile>().AddAsync(otherProfile);
        await fixture.UnitOfWork.SaveChangesAsync();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            orchestrator.ReviewErrorAsync(otherProfile.Id, error.Id, "18", 30));

        Assert.Single(await fixture.UnitOfWork.Repository<TaskAttempt>().GetAllAsync());
        Assert.Equal(1, error.MistakeCount);
    }

    [Fact]
    public void PlacementRequiresConfirmationAfterOneAttempt()
    {
        using var fixture = new SqliteTestFixture();
        var topic = fixture.Catalog.FindTopic("math-arithmetic")!;
        var engine = new PlacementEngine();
        var one = engine.Evaluate(topic, new[] { new TaskAttempt { TopicId = topic.Id, IsCorrect = true, CreatedUtc = fixture.Clock.UtcNow, Seconds = 30, Difficulty = Difficulty.Foundation } }, fixture.Clock.UtcNow);
        Assert.Equal(SkillStage.Learning, one.Stage);
        Assert.True(one.Mastery <= 0.39);
    }

    [Fact]
    public async Task DailyPlanUsesExactWorkloadAndDoesNotCreateDebt()
    {
        await using var fixture = new SqliteTestFixture();
        await fixture.InitializeAsync();
        var planner = new DailyPlanner(fixture.UnitOfWork, fixture.Catalog, fixture.Clock, new PlacementEngine());
        var plan = await planner.GetOrCreatePlanAsync(fixture.Profile.Id, 60);
        Assert.Equal(60, plan.Missions.Sum(mission => mission.PlannedMinutes));
        Assert.True(plan.Missions.Count >= 4);
        var again = await planner.GetOrCreatePlanAsync(fixture.Profile.Id, 60);
        Assert.Equal(plan.Missions.Count, again.Missions.Count);
        fixture.Clock.Advance(TimeSpan.FromDays(2));
        var next = await planner.GetOrCreatePlanAsync(fixture.Profile.Id, 30);
        Assert.Equal(30, next.Missions.Sum(mission => mission.PlannedMinutes));
        Assert.All(next.Missions, mission => Assert.Equal(fixture.Clock.Today, DateOnly.FromDateTime(mission.PlanDate)));
    }

    [Fact]
    public async Task DiagnosticPersistsAnswersAndReturnsThreeRecommendations()
    {
        await using var fixture = new SqliteTestFixture();
        await fixture.InitializeAsync();
        var orchestrator = fixture.CreateOrchestrator();
        var service = new DiagnosticService(fixture.Catalog, orchestrator, new PlacementEngine(), fixture.Clock, new DiagnosticReadService(fixture.UnitOfWork));
        var session = service.CreateSession(fixture.Profile.Id);
        Assert.True(session.Questions.Count >= 6);
        var answers = session.Questions.ToDictionary(question => question.Id, question => question.CorrectAnswer);
        var result = await service.SubmitAsync(session, answers);
        Assert.Equal(3, result.Subjects.Count);
        Assert.All(result.Subjects, subject => Assert.False(string.IsNullOrWhiteSpace(subject.RecommendedTopicId)));
        Assert.Equal(session.Questions.Count, (await fixture.UnitOfWork.Repository<TaskAttempt>().GetAllAsync()).Count);
    }

    [Fact]
    public async Task BossCanBePassedAndRewardIsStoredOnce()
    {
        await using var fixture = new SqliteTestFixture();
        await fixture.InitializeAsync();
        var orchestrator = fixture.CreateOrchestrator();
        var progression = new ProgressionService(fixture.UnitOfWork, new EgeUltra.Storage.Services.CoinService(fixture.Context, fixture.Clock), fixture.Clock);
        var engine = new BossEngine(fixture.Catalog, new AnswerGrader(), fixture.UnitOfWork, orchestrator, progression, fixture.Clock);
        var session = engine.Start(fixture.Profile.Id, "math-boss-foundation");
        BossSubmissionResult? result = null;
        while (session.CurrentTask is not null)
        {
            var task = session.CurrentTask;
            result = await engine.SubmitAsync(session, task.CorrectAnswer, 20);
        }
        Assert.NotNull(result);
        Assert.True(result!.Passed);
        Assert.Equal(5, result.Score);
        var battle = (await fixture.UnitOfWork.Repository<BossBattle>().GetAllAsync()).Single();
        Assert.True(battle.Passed);
        Assert.True(battle.XpAwarded > 0);
        var repeat = await progression.AwardBossAsync(fixture.Profile.Id, battle.BossId, 120);
        Assert.Equal(0, repeat.AwardedXp);
    }

    [Fact]
    public async Task ExamAutosavesAnswersAndDoesNotInventOfficialScore()
    {
        await using var fixture = new SqliteTestFixture();
        await fixture.InitializeAsync();
        var conversions = new InMemoryScoreConversionProvider();
        var service = new ExamService(fixture.Catalog, new AnswerGrader(), fixture.UnitOfWork, fixture.Clock, conversions, new ExamImportService(fixture.UnitOfWork));
        var variant = service.CreateTrainingVariant(SubjectId.Mathematics, 2026);
        var session = await service.StartAsync(fixture.Profile.Id, variant);
        var first = session.CurrentTask!;
        await service.SaveAnswerAsync(session, first.Id, first.CorrectAnswer);
        var result = await service.FinishAsync(session);
        Assert.Equal(variant.Tasks.Count, result.TotalCount);
        Assert.Null(result.TestScore);
        Assert.Contains("не официальная", result.Warning, StringComparison.OrdinalIgnoreCase);
        var saved = await fixture.UnitOfWork.Repository<ExamAttempt>().GetByIdAsync(session.AttemptId);
        Assert.NotNull(saved!.CompletedUtc);
        Assert.Contains(first.Id, saved.AnswersJson);
    }

    [Fact]
    public async Task ExamEnforcesOwnershipCompletedStateAndDeadline()
    {
        await using var fixture = new SqliteTestFixture();
        await fixture.InitializeAsync();
        var service = new ExamService(fixture.Catalog, new AnswerGrader(), fixture.UnitOfWork, fixture.Clock,
            new InMemoryScoreConversionProvider(), new ExamImportService(fixture.UnitOfWork));
        var variant = service.CreateTrainingVariant(SubjectId.Mathematics, 2026);
        await Assert.ThrowsAsync<KeyNotFoundException>(() => service.StartAsync(Guid.NewGuid(), variant));
        var session = await service.StartAsync(fixture.Profile.Id, variant);
        var first = session.CurrentTask!;
        var foreignSession = new ExamSession
        {
            ProfileId = Guid.NewGuid(),
            AttemptId = session.AttemptId,
            Variant = variant,
            StartedUtc = session.StartedUtc
        };

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.SaveAnswerAsync(foreignSession, first.Id, "foreign"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.FinishAsync(foreignSession));
        var untouched = await fixture.UnitOfWork.Repository<ExamAttempt>().GetByIdAsync(session.AttemptId);
        Assert.Equal("{}", untouched!.AnswersJson);
        Assert.Null(untouched.CompletedUtc);
        Assert.False(foreignSession.IsCompleted);

        fixture.Clock.Advance(TimeSpan.FromSeconds(variant.TimeLimitSeconds + 1));
        Assert.Equal(0, session.RemainingSeconds(fixture.Clock.UtcNow));
        await service.SaveAnswerAsync(session, first.Id, first.CorrectAnswer);
        await service.FinishAsync(session);
        Assert.True(session.IsCompleted);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SaveAnswerAsync(session, first.Id, "changed after completion"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.FinishAsync(session));
        var saved = await fixture.UnitOfWork.Repository<ExamAttempt>().GetByIdAsync(session.AttemptId);
        Assert.Contains(first.Id, saved!.AnswersJson);
        Assert.DoesNotContain("changed after completion", saved.AnswersJson);
        Assert.NotNull(saved.CompletedUtc);
        Assert.Single(await fixture.UnitOfWork.Repository<ExamAttempt>().GetAllAsync());
    }

    [Fact]
    public async Task TopicAccessChecksNestedPrerequisitesAndProfileOwnership()
    {
        await using var fixture = new SqliteTestFixture();
        await fixture.InitializeAsync();
        var access = new TopicAccessService(fixture.Catalog, new PlacementEngine());
        var topics = fixture.Catalog.GetTopics(SubjectId.Mathematics);
        var candidate = topics.FirstOrDefault(topic => topic.PrerequisiteIds.Any(id =>
        {
            var prerequisite = fixture.Catalog.FindTopic(id);
            return prerequisite?.PrerequisiteIds.Any(nestedId => !topic.PrerequisiteIds.Contains(nestedId)) == true;
        }));
        Assert.NotNull(candidate);
        var directProgress = candidate!.PrerequisiteIds.Select(id => new TopicProgress
        {
            ProfileId = fixture.Profile.Id,
            TopicId = id,
            SubjectId = SubjectId.Mathematics,
            Stage = SkillStage.Confident
        }).ToArray();

        var locked = access.GetTopics(SubjectId.Mathematics, fixture.Profile.Id, directProgress)
            .Single(item => item.Topic.Id == candidate.Id);
        Assert.False(locked.IsUnlocked);

        var allConfident = topics.Select(topic => new TopicProgress
        {
            ProfileId = fixture.Profile.Id,
            TopicId = topic.Id,
            SubjectId = SubjectId.Mathematics,
            Stage = SkillStage.Confident
        }).ToArray();
        Assert.True(access.GetTopics(SubjectId.Mathematics, fixture.Profile.Id, allConfident)
            .Single(item => item.Topic.Id == candidate.Id).IsUnlocked);

        var foreignProgress = allConfident.Select(item => new TopicProgress
        {
            ProfileId = Guid.NewGuid(),
            TopicId = item.TopicId,
            SubjectId = item.SubjectId,
            Stage = SkillStage.Confident
        }).ToArray();
        Assert.False(access.GetTopics(SubjectId.Mathematics, fixture.Profile.Id, foreignProgress)
            .Single(item => item.Topic.Id == candidate.Id).IsUnlocked);
    }

    [Fact]
    public async Task DashboardUsesRealAttemptsAndCatalogTopicTitle()
    {
        await using var fixture = new SqliteTestFixture();
        await fixture.InitializeAsync();
        await fixture.CreateOrchestrator().SubmitAnswerAsync(fixture.Profile.Id, "math-arithmetic-1", "18", 20, 0);
        var service = new DashboardService(fixture.UnitOfWork, fixture.Catalog, fixture.Clock,
            new ScorePredictor(fixture.UnitOfWork, fixture.Catalog), new PlacementEngine());

        var snapshot = await service.GetAsync(fixture.Profile.Id);

        Assert.Equal(1, snapshot.TotalAttempts);
        Assert.Equal(1, snapshot.Subjects.Sum(subject => subject.Attempts));
        Assert.False(string.IsNullOrWhiteSpace(snapshot.ContinueTopicId));
        Assert.Equal(fixture.Catalog.FindTopic(snapshot.ContinueTopicId!)!.Title, snapshot.ContinueTopicTitle);
        Assert.Equal(1, snapshot.RecentAttempts.Count);
        Assert.Contains(snapshot.Achievements, achievement => achievement.Code == "first-steps");
    }

    [Fact]
    public async Task PredictorWarnsUntilThreeScoredExamsExist()
    {
        await using var fixture = new SqliteTestFixture();
        await fixture.InitializeAsync();
        var predictor = new ScorePredictor(fixture.UnitOfWork, fixture.Catalog);
        var empty = await predictor.PredictAsync(fixture.Profile.Id);
        Assert.All(empty, forecast => Assert.Null(forecast.PredictedMinimum));
        for (var index = 0; index < 3; index++)
            await fixture.UnitOfWork.Repository<ExamAttempt>().AddAsync(new ExamAttempt { ProfileId = fixture.Profile.Id, SubjectId = SubjectId.Mathematics, CompletedUtc = fixture.Clock.UtcNow.AddDays(index), TestScore = 78 + index, PrimaryScore = 20 + index, VariantId = $"v{index}", VariantTitle = "Test" });
        await fixture.UnitOfWork.SaveChangesAsync();
        var forecast = (await predictor.PredictAsync(fixture.Profile.Id)).Single(item => item.SubjectId == SubjectId.Mathematics);
        Assert.NotNull(forecast.PredictedMinimum);
        Assert.True(forecast.Confidence > 0);
    }
}
