using EgeUltra.Core.Models;

namespace EgeUltra.Core.Abstractions;

public sealed record XpAwardResult(int AwardedXp, int TotalXp, int Level, bool LeveledUp, IReadOnlyList<string> UnlockedAchievements)
{
    public int AwardedCoins { get; init; }
}

public interface IProgressionService
{
    int GetLevel(int totalXp);
    int GetXpForNextLevel(int totalXp);
    Task<XpAwardResult> AwardTaskAsync(Guid profileId, string taskId, Difficulty difficulty, bool firstCorrect, CancellationToken cancellationToken = default);
    Task<XpAwardResult> AwardBossAsync(Guid profileId, string bossId, int baseXp, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<string>> CheckAchievementsAsync(Guid profileId, CancellationToken cancellationToken = default);
    Task RegisterStudyDayAsync(Guid profileId, CancellationToken cancellationToken = default);
}
