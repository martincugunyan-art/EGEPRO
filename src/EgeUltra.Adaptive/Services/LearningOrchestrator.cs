using EgeUltra.Adaptive.Placement;
using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Content;
using EgeUltra.Core.Learning;
using EgeUltra.Core.Models;

namespace EgeUltra.Adaptive.Services;

public sealed record LearningSubmissionResult(
    GradeResult Grade,
    int AwardedXp,
    int TotalXp,
    int Level,
    SkillStage Stage,
    double Mastery,
    ErrorEntry? ErrorEntry,
    string? RecommendedTopicId,
    IReadOnlyList<string> UnlockedAchievements,
    bool RequiresHumanReview,
    int AwardedCoins = 0);

public sealed class LearningOrchestrator
{
    private static readonly int[] ReviewIntervals = { 1, 3, 7, 14, 30 };
    private readonly IUnitOfWork _unitOfWork;
    private readonly IContentCatalog _catalog;
    private readonly IAnswerGrader _grader;
    private readonly IProgressionService _progression;
    private readonly IClock _clock;
    private readonly ErrorClassifier _errorClassifier;
    private readonly PlacementEngine _placement;

    public LearningOrchestrator(
        IUnitOfWork unitOfWork,
        IContentCatalog catalog,
        IAnswerGrader grader,
        IProgressionService progression,
        IClock clock,
        ErrorClassifier errorClassifier,
        PlacementEngine placement)
    {
        _unitOfWork = unitOfWork;
        _catalog = catalog;
        _grader = grader;
        _progression = progression;
        _clock = clock;
        _errorClassifier = errorClassifier;
        _placement = placement;
    }

    public async Task<LearningSubmissionResult> SubmitAnswerAsync(
        Guid profileId,
        string taskId,
        string? answer,
        int seconds,
        int hintsUsed,
        CancellationToken cancellationToken = default)
    {
        var task = _catalog.FindTask(taskId) ?? throw new KeyNotFoundException($"Task {taskId} was not found.");
        var topic = _catalog.FindTopic(task.TopicId) ?? throw new KeyNotFoundException($"Topic {task.TopicId} was not found.");
        var attemptsRepository = _unitOfWork.Repository<TaskAttempt>();
        var allAttempts = await attemptsRepository.GetAllAsync(cancellationToken);
        var previous = allAttempts.Where(attempt => attempt.ProfileId == profileId && attempt.TaskId == taskId).ToArray();
        var grade = _grader.Grade(task, answer);
        var profile = await _unitOfWork.Repository<UserProfile>().GetByIdAsync(profileId, cancellationToken)
            ?? throw new KeyNotFoundException($"Profile {profileId} was not found.");

        await _progression.RegisterStudyDayAsync(profileId, cancellationToken);
        var firstCorrect = grade.IsCorrect && previous.All(attempt => !attempt.IsCorrect);
        var xp = grade.IsCorrect
            ? await _progression.AwardTaskAsync(profileId, taskId, task.Difficulty, firstCorrect, cancellationToken)
            : new XpAwardResult(0, profile.Xp, profile.Level, false, Array.Empty<string>());

        var attempt = new TaskAttempt
        {
            ProfileId = profileId,
            TaskId = task.Id,
            TopicId = topic.Id,
            SubjectId = task.SubjectId,
            Answer = answer ?? string.Empty,
            IsCorrect = grade.IsCorrect,
            RequiresHumanReview = grade.RequiresHumanReview,
            AttemptNumber = previous.Length + 1,
            Seconds = Math.Max(0, seconds),
            HintsUsed = Math.Max(0, hintsUsed),
            XpAwarded = xp.AwardedXp,
            Difficulty = task.Difficulty,
            ErrorCategory = grade.IsCorrect || grade.RequiresHumanReview ? null : _errorClassifier.Classify(task, answer ?? string.Empty, seconds, hintsUsed, previous.Length + 1),
            CreatedUtc = _clock.UtcNow
        };
        await attemptsRepository.AddAsync(attempt, cancellationToken);

        // Extended response/code is persisted, but is never treated as an automatically
        // correct answer or as a mastery/XP event. A human reviewer must evaluate it.
        if (grade.RequiresHumanReview)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            var reviewedProgress = (await _unitOfWork.Repository<TopicProgress>().GetAllAsync(cancellationToken))
                .FirstOrDefault(item => item.ProfileId == profileId && item.TopicId == topic.Id);
            var reviewedRecommendation = _placement.RecommendNext(topic.SubjectId, _catalog,
                (await _unitOfWork.Repository<TopicProgress>().GetAllAsync(cancellationToken))
                .Where(item => item.ProfileId == profileId).ToArray());
            return new LearningSubmissionResult(grade, 0, profile.Xp, profile.Level,
                reviewedProgress?.Stage ?? SkillStage.NotStarted, reviewedProgress?.Mastery ?? 0,
                null, reviewedRecommendation.Id, Array.Empty<string>(), true);
        }

        var error = await UpdateErrorBookAsync(profileId, task, attempt, grade, cancellationToken);
        var progress = await UpdateProgressAsync(profileId, topic, allAttempts.Concat(new[] { attempt }).ToArray(), grade, error, cancellationToken);
        await UpdateMissionsAsync(profileId, topic.Id, grade.IsCorrect, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        var achievements = await _progression.CheckAchievementsAsync(profileId, cancellationToken);
        var allProgress = await _unitOfWork.Repository<TopicProgress>().GetAllAsync(cancellationToken);
        var recommendation = _placement.RecommendNext(topic.SubjectId, _catalog,
            allProgress.Where(item => item.ProfileId == profileId).ToArray());

        return new LearningSubmissionResult(
            grade,
            xp.AwardedXp,
            profile.Xp,
            profile.Level,
            progress.Stage,
            progress.Mastery,
            error,
            recommendation.Id,
            xp.UnlockedAchievements.Concat(achievements).Distinct().ToArray(),
            grade.RequiresHumanReview,
            xp.AwardedCoins);
    }

    public async Task<ErrorEntry> ReviewErrorAsync(Guid profileId, Guid errorId, string? answer, int seconds, CancellationToken cancellationToken = default)
    {
        var error = await _unitOfWork.Repository<ErrorEntry>().GetByIdAsync(errorId, cancellationToken)
            ?? throw new KeyNotFoundException($"Error {errorId} was not found.");
        if (error.ProfileId != profileId)
            throw new UnauthorizedAccessException("The error belongs to another profile.");
        await SubmitAnswerAsync(profileId, error.TaskId, answer, seconds, 0, cancellationToken);
        return await _unitOfWork.Repository<ErrorEntry>().GetByIdAsync(errorId, cancellationToken)
            ?? throw new KeyNotFoundException($"Error {errorId} disappeared after review.");
    }

    private async Task<ErrorEntry?> UpdateErrorBookAsync(Guid profileId, LearningTask task, TaskAttempt attempt, GradeResult grade, CancellationToken cancellationToken)
    {
        if (grade.RequiresHumanReview)
            return null;
        var repository = _unitOfWork.Repository<ErrorEntry>();
        var errors = await repository.GetAllAsync(cancellationToken);
        var existing = errors.FirstOrDefault(item => item.ProfileId == profileId && item.TaskId == task.Id && item.Status != ErrorStatus.Resolved);
        if (!grade.IsCorrect)
        {
            if (existing is null)
            {
                existing = new ErrorEntry { ProfileId = profileId, TaskId = task.Id, TopicId = task.TopicId, SubjectId = task.SubjectId, Prompt = task.Prompt, CorrectAnswer = task.CorrectAnswer, Explanation = task.Explanation, MistakeCount = 0, CreatedUtc = _clock.UtcNow };
                await repository.AddAsync(existing, cancellationToken);
            }
            existing.UserAnswer = attempt.Answer;
            existing.Category = attempt.ErrorCategory ?? ErrorCategory.Unclassified;
            existing.MistakeCount++;
            existing.ConsecutiveCorrect = 0;
            existing.ReviewCount = 0;
            existing.Status = ErrorStatus.NeedsReview;
            existing.NextReviewUtc = _clock.UtcNow.AddDays(ReviewIntervals[0]);
            existing.LastReviewedUtc = _clock.UtcNow;
            await repository.UpdateAsync(existing, cancellationToken);
            return existing;
        }

        if (existing is null)
            return null;
        existing.ConsecutiveCorrect++;
        existing.ReviewCount++;
        existing.LastReviewedUtc = _clock.UtcNow;
        existing.Status = existing.ConsecutiveCorrect >= 2 ? ErrorStatus.Resolved : ErrorStatus.Improving;
        var interval = ReviewIntervals[Math.Min(existing.ReviewCount, ReviewIntervals.Length - 1)];
        existing.NextReviewUtc = existing.Status == ErrorStatus.Resolved ? null : _clock.UtcNow.AddDays(interval);
        await repository.UpdateAsync(existing, cancellationToken);
        return existing;
    }

    private async Task<TopicProgress> UpdateProgressAsync(Guid profileId, LearningTopic topic, IReadOnlyCollection<TaskAttempt> attempts, GradeResult grade, ErrorEntry? error, CancellationToken cancellationToken)
    {
        var repository = _unitOfWork.Repository<TopicProgress>();
        var all = await repository.GetAllAsync(cancellationToken);
        var progress = all.FirstOrDefault(item => item.ProfileId == profileId && item.TopicId == topic.Id);
        if (grade.RequiresHumanReview)
            return progress ?? new TopicProgress { ProfileId = profileId, TopicId = topic.Id, SubjectId = topic.SubjectId };
        if (progress is null)
        {
            progress = new TopicProgress { ProfileId = profileId, TopicId = topic.Id, SubjectId = topic.SubjectId };
            await repository.AddAsync(progress, cancellationToken);
        }
        var previousStage = progress.Stage;
        var topicAttempts = attempts.Where(item => item.ProfileId == profileId && item.TopicId == topic.Id).ToArray();
        var placement = _placement.Evaluate(topic, topicAttempts, _clock.UtcNow);
        progress.Attempts = topicAttempts.Length;
        progress.CorrectAttempts = topicAttempts.Count(item => item.IsCorrect);
        progress.HintsUsed = topicAttempts.Sum(item => item.HintsUsed);
        progress.TotalSeconds = topicAttempts.Sum(item => item.Seconds);
        progress.LastPracticedUtc = _clock.UtcNow;
        progress.Mastery = placement.Mastery;
        progress.RetentionScore = placement.Retention;
        progress.Stage = placement.Stage;
        if (!grade.IsCorrect && error is { MistakeCount: > 1 } && previousStage > SkillStage.Learning)
            progress.Stage = previousStage - 1;
        if (progress.Stage == SkillStage.Master)
            progress.MasteredUtc ??= _clock.UtcNow;
        await repository.UpdateAsync(progress, cancellationToken);
        if (previousStage != progress.Stage)
        {
            await _unitOfWork.Repository<SkillHistory>().AddAsync(new SkillHistory
            {
                ProfileId = profileId,
                TopicId = topic.Id,
                SubjectId = topic.SubjectId,
                PreviousStage = previousStage,
                NewStage = progress.Stage,
                Mastery = progress.Mastery,
                ChangedUtc = _clock.UtcNow,
                Reason = placement.Reason
            }, cancellationToken);
        }
        return progress;
    }

    private async Task UpdateMissionsAsync(Guid profileId, string topicId, bool correct, CancellationToken cancellationToken)
    {
        if (!correct)
            return;
        var repository = _unitOfWork.Repository<StudyMission>();
        var missions = await repository.GetAllAsync(cancellationToken);
        var today = _clock.Today.ToDateTime(TimeOnly.MinValue);
        foreach (var mission in missions.Where(item => item.ProfileId == profileId && item.PlanDate == today && item.TopicId == topicId && item.Status != MissionStatus.Completed))
        {
            mission.CompletedTaskCount = Math.Min(mission.TaskCount, mission.CompletedTaskCount + 1);
            mission.Status = mission.CompletedTaskCount >= mission.TaskCount ? MissionStatus.Completed : MissionStatus.InProgress;
            if (mission.Status == MissionStatus.Completed && !mission.RewardGranted)
            {
                var profile = await _unitOfWork.Repository<UserProfile>().GetByIdAsync(profileId, cancellationToken);
                if (profile is not null)
                {
                    profile.Xp += mission.XpReward;
                    profile.Level = _progression.GetLevel(profile.Xp);
                    mission.RewardGranted = true;
                    await _unitOfWork.Repository<UserProfile>().UpdateAsync(profile, cancellationToken);
                }
            }
            await repository.UpdateAsync(mission, cancellationToken);
        }
    }
}
