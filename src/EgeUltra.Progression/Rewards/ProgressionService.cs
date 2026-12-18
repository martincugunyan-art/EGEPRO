using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Models;
using EgeUltra.Progression.Rewards;

namespace EgeUltra.Progression.Rewards;

public sealed class ProgressionService : IProgressionService
{
    private const int DailyXpCap = 500;
    private const int DailyCoinCap = 40;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICoinService _coins;
    private readonly IClock _clock;

    public ProgressionService(IUnitOfWork unitOfWork, ICoinService coins, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _coins = coins;
        _clock = clock;
    }

    public int GetLevel(int totalXp) => LevelCurve.GetLevel(totalXp);
    public int GetXpForNextLevel(int totalXp) => LevelCurve.GetXpForNextLevel(totalXp);

    public async Task<XpAwardResult> AwardTaskAsync(Guid profileId, string taskId, Difficulty difficulty, bool firstCorrect, CancellationToken cancellationToken = default)
    {
        var profile = await GetProfileAsync(profileId, cancellationToken);
        var attempts = await _unitOfWork.Repository<TaskAttempt>().GetAllAsync(cancellationToken);
        var previous = attempts.Where(attempt => attempt.ProfileId == profileId && attempt.TaskId == taskId).ToArray();
        var today = _clock.Today;
        var todayAttempts = attempts.Where(attempt => attempt.ProfileId == profileId && DateOnly.FromDateTime(attempt.CreatedUtc) == today).ToArray();
        var earnedToday = todayAttempts.Sum(attempt => attempt.XpAwarded);
        var oldLevel = profile.Level;
        var award = CalculateTaskXp(difficulty, firstCorrect, previous, todayAttempts.Length, earnedToday);

        profile.Xp = Math.Max(0, profile.Xp + award);
        profile.Level = GetLevel(profile.Xp);
        await _unitOfWork.Repository<UserProfile>().UpdateAsync(profile, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        var coins = award > 0 && firstCorrect && previous.All(attempt => !attempt.IsCorrect)
            ? await _coins.AwardAsync(profileId, "task", taskId, CoinsForDifficulty(difficulty), DailyCoinCap, cancellationToken)
            : 0;
        var unlocked = await CheckAchievementsAsync(profileId, cancellationToken);
        return new XpAwardResult(award, profile.Xp, profile.Level, profile.Level > oldLevel, unlocked) { AwardedCoins = coins };
    }

    public async Task<XpAwardResult> AwardBossAsync(Guid profileId, string bossId, int baseXp, CancellationToken cancellationToken = default)
    {
        var profile = await GetProfileAsync(profileId, cancellationToken);
        var battles = await _unitOfWork.Repository<BossBattle>().GetAllAsync(cancellationToken);
        var alreadyRewarded = battles.Any(battle => battle.ProfileId == profileId && battle.BossId == bossId && battle.Passed && battle.XpAwarded > 0);
        var award = alreadyRewarded ? 0 : Math.Max(0, baseXp);
        var oldLevel = profile.Level;
        profile.Xp += award;
        profile.Level = GetLevel(profile.Xp);
        await _unitOfWork.Repository<UserProfile>().UpdateAsync(profile, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        var coins = award > 0
            ? await _coins.AwardAsync(profileId, "boss", bossId, Math.Max(1, baseXp / 10), DailyCoinCap, cancellationToken)
            : 0;
        var unlocked = await CheckAchievementsAsync(profileId, cancellationToken);
        return new XpAwardResult(award, profile.Xp, profile.Level, profile.Level > oldLevel, unlocked) { AwardedCoins = coins };
    }

    public async Task<IReadOnlyList<string>> CheckAchievementsAsync(Guid profileId, CancellationToken cancellationToken = default)
    {
        var profile = await GetProfileAsync(profileId, cancellationToken);
        var attempts = (await _unitOfWork.Repository<TaskAttempt>().GetAllAsync(cancellationToken)).Where(item => item.ProfileId == profileId).ToArray();
        var battles = (await _unitOfWork.Repository<BossBattle>().GetAllAsync(cancellationToken)).Where(item => item.ProfileId == profileId).ToArray();
        var exams = (await _unitOfWork.Repository<ExamAttempt>().GetAllAsync(cancellationToken)).Where(item => item.ProfileId == profileId && item.CompletedUtc.HasValue).ToArray();
        var progress = (await _unitOfWork.Repository<TopicProgress>().GetAllAsync(cancellationToken)).Where(item => item.ProfileId == profileId).ToArray();
        var errors = (await _unitOfWork.Repository<ErrorEntry>().GetAllAsync(cancellationToken)).Where(item => item.ProfileId == profileId).ToArray();
        var achievements = (await _unitOfWork.Repository<Achievement>().GetAllAsync(cancellationToken)).Where(item => item.ProfileId == profileId).ToArray();
        var unlocked = new List<string>();

        await UnlockIfAsync("first-steps", attempts.Length >= 1);
        await UnlockIfAsync("hundred-tasks", attempts.Length >= 100);
        await UnlockIfAsync("first-boss", battles.Any(item => item.Passed));
        await UnlockIfAsync("week-streak", profile.StreakDays >= 7);
        await UnlockIfAsync("first-master", progress.Any(item => item.Stage == SkillStage.Master && item.Attempts >= 6));
        await UnlockIfAsync("first-exam", exams.Length >= 1);
        await UnlockIfAsync("eighty-plus", exams.Any(item => item.TestScore >= 80));
        await UnlockIfAsync("error-explorer", errors.Count(item => item.Status == ErrorStatus.Resolved) >= 5);
        if (unlocked.Count > 0)
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        return unlocked;

        async Task UnlockIfAsync(string code, bool condition)
        {
            if (!condition || achievements.Any(item => item.Code == code))
                return;
            var definition = AchievementCatalog.Get(code);
            var achievement = new Achievement
            {
                ProfileId = profileId,
                Code = definition.Code,
                Title = definition.Title,
                Description = definition.Description,
                UnlockedUtc = _clock.UtcNow,
                XpAwarded = definition.Xp
            };
            await _unitOfWork.Repository<Achievement>().AddAsync(achievement, cancellationToken);
            profile.Xp += definition.Xp;
            profile.Level = GetLevel(profile.Xp);
            unlocked.Add(definition.Title);
        }
    }

    public async Task RegisterStudyDayAsync(Guid profileId, CancellationToken cancellationToken = default)
    {
        var profile = await GetProfileAsync(profileId, cancellationToken);
        var today = _clock.Today;
        var last = profile.LastStudyDate.HasValue ? DateOnly.FromDateTime(profile.LastStudyDate.Value) : (DateOnly?)null;
        if (last == today)
            return;
        profile.StreakDays = last == today.AddDays(-1) ? profile.StreakDays + 1 : 1;
        profile.LastStudyDate = _clock.UtcNow;
        await _unitOfWork.Repository<UserProfile>().UpdateAsync(profile, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await CheckAchievementsAsync(profileId, cancellationToken);
    }

    private async Task<UserProfile> GetProfileAsync(Guid profileId, CancellationToken cancellationToken)
    {
        var profile = await _unitOfWork.Repository<UserProfile>().GetByIdAsync(profileId, cancellationToken);
        return profile ?? throw new KeyNotFoundException($"Profile {profileId} was not found.");
    }

    private static int CoinsForDifficulty(Difficulty difficulty) => difficulty switch
    {
        Difficulty.Foundation => 2,
        Difficulty.Basic => 3,
        Difficulty.Intermediate => 4,
        Difficulty.Advanced => 5,
        Difficulty.Exam => 6,
        _ => 1
    };

    private static int CalculateTaskXp(Difficulty difficulty, bool firstCorrect, IReadOnlyCollection<TaskAttempt> previous, int todayAttempts, int earnedToday)
    {
        if (earnedToday >= DailyXpCap || todayAttempts >= 12)
            return 0;
        var baseXp = difficulty switch
        {
            Difficulty.Foundation => 8,
            Difficulty.Basic => 12,
            Difficulty.Intermediate => 20,
            Difficulty.Advanced => 32,
            Difficulty.Exam => 45,
            _ => 5
        };
        var priorCorrect = previous.Count(attempt => attempt.IsCorrect);
        if (!firstCorrect || priorCorrect > 0)
        {
            if (difficulty <= Difficulty.Basic || todayAttempts >= 2)
                return 0;
            baseXp = Math.Max(1, baseXp / 4);
        }
        return Math.Min(baseXp, DailyXpCap - earnedToday);
    }
}
