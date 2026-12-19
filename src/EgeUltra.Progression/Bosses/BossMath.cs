using EgeUltra.Core.Models;

namespace EgeUltra.Progression.Bosses;

public static class BossMath
{
    public static int HealthAfterAnswer(int currentHealth, bool correct, Difficulty difficulty)
    {
        if (!correct) return currentHealth;
        var damage = difficulty switch
        {
            Difficulty.Foundation => 8,
            Difficulty.Basic => 10,
            Difficulty.Intermediate => 14,
            Difficulty.Advanced => 18,
            Difficulty.Exam => 22,
            _ => 5
        };
        return Math.Max(0, currentHealth - damage);
    }

    public static bool IsPassed(int score, int maxScore, double passingRatio) =>
        maxScore > 0 && score / (double)maxScore >= passingRatio;

    public static int RemainingSeconds(DateTime startedUtc, int limitSeconds, DateTime utcNow) =>
        Math.Max(0, limitSeconds - (int)Math.Floor((utcNow - startedUtc).TotalSeconds));
}
