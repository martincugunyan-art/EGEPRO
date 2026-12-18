namespace EgeUltra.Progression.Rewards;

public static class LevelCurve
{
    public const int XpPerLevelBase = 120;
    public const double LevelExponent = 1.35;

    public static int GetLevel(int totalXp)
    {
        if (totalXp <= 0) return 1;
        var level = 1;
        while (level < 100 && totalXp >= GetThreshold(level + 1))
            level++;
        return level;
    }

    public static int GetThreshold(int level)
    {
        if (level <= 1) return 0;
        return (int)Math.Round(XpPerLevelBase * Math.Pow(level - 1, LevelExponent), MidpointRounding.AwayFromZero);
    }

    public static int GetXpForNextLevel(int totalXp)
    {
        var level = GetLevel(totalXp);
        return Math.Max(0, GetThreshold(level + 1) - totalXp);
    }

    public static double GetLevelProgress(int totalXp)
    {
        var level = GetLevel(totalXp);
        var current = GetThreshold(level);
        var next = GetThreshold(level + 1);
        return next <= current ? 1 : Math.Clamp((totalXp - current) / (double)(next - current), 0, 1);
    }
}
