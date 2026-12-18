using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Content;
using EgeUltra.Core.Models;

namespace EgeUltra.Adaptive.Placement;

public sealed class PlacementEngine
{
    public TopicPlacement Evaluate(LearningTopic topic, IEnumerable<TaskAttempt> attempts, DateTime utcNow)
    {
        var history = attempts.Where(attempt => attempt.TopicId == topic.Id).OrderBy(attempt => attempt.CreatedUtc).ToArray();
        if (history.Length == 0)
            return new TopicPlacement(SkillStage.NotStarted, 0, 0, "Диагностика ещё не проводилась");

        var weightedCorrect = 0.0;
        var totalWeight = 0.0;
        for (var index = 0; index < history.Length; index++)
        {
            var weight = 1.0 + index / (double)Math.Max(1, history.Length - 1);
            weightedCorrect += (history[index].IsCorrect ? 1 : 0) * weight;
            totalWeight += weight;
        }
        var accuracy = totalWeight == 0 ? 0 : weightedCorrect / totalWeight;
        var recent = history.TakeLast(Math.Min(4, history.Length)).ToArray();
        var recentAccuracy = recent.Average(attempt => attempt.IsCorrect ? 1 : 0);
        var hintPenalty = history.Sum(attempt => attempt.HintsUsed) / (double)Math.Max(1, history.Length * 2);
        var timeScore = history.Average(attempt =>
        {
            var expected = Math.Max(30, attempt.Difficulty == Difficulty.Foundation ? 45 : 120);
            return Math.Clamp(1.15 - Math.Abs(attempt.Seconds - expected) / (double)expected, 0, 1);
        });
        var retention = CalculateRetention(history, utcNow);
        var mastery = Math.Clamp(0.55 * accuracy + 0.25 * recentAccuracy + 0.1 * timeScore + 0.1 * retention - Math.Min(0.2, hintPenalty * 0.1), 0, 1);

        // One mistake is a hypothesis, not proof. At least two attempts and a recent confirmation are required.
        if (history.Length < 2)
            mastery = Math.Min(mastery, 0.39);
        if (recent.Length < 2 || recent.Count(attempt => attempt.IsCorrect) < 1)
            mastery = Math.Min(mastery, 0.58);

        var stage = mastery >= 0.9 && history.Count(attempt => attempt.IsCorrect) >= 6 && retention >= 0.45
            ? SkillStage.Master
            : mastery >= 0.78 && history.Count(attempt => attempt.IsCorrect) >= 4
                ? SkillStage.Confident
                : mastery >= 0.55 && history.Length >= 2
                    ? SkillStage.Practicing
                    : SkillStage.Learning;
        var reason = $"Точность {accuracy:P0}; последних ответов: {recentAccuracy:P0}; подсказки и время учтены. Нужны подтверждающие попытки для повышения стадии.";
        return new TopicPlacement(stage, mastery, retention, reason);
    }

    public string? FindPrerequisiteGap(LearningTopic topic, IContentCatalog catalog, IReadOnlyCollection<TopicProgress> progress)
    {
        var visited = new HashSet<string>(StringComparer.Ordinal);
        return FindGap(topic, catalog, progress, visited);
    }

    public LearningTopic RecommendNext(SubjectId subjectId, IContentCatalog catalog, IReadOnlyCollection<TopicProgress> progress)
    {
        var topics = catalog.GetTopics(subjectId);
        var progressByTopic = progress.ToDictionary(item => item.TopicId, StringComparer.Ordinal);
        foreach (var topic in topics)
        {
            var gap = FindPrerequisiteGap(topic, catalog, progress);
            if (gap is not null)
                return catalog.FindTopic(gap) ?? topic;
            if (!progressByTopic.TryGetValue(topic.Id, out var state) || state.Stage < SkillStage.Confident)
                return topic;
        }
        return topics.Last();
    }

    private static string? FindGap(LearningTopic topic, IContentCatalog catalog, IReadOnlyCollection<TopicProgress> progress, HashSet<string> visiting)
    {
        // This is a recursion stack, not a global visited set: a shared prerequisite
        // must be checked independently in every branch. A cycle is a blocking gap.
        if (!visiting.Add(topic.Id))
            return topic.Id;
        try
        {
            foreach (var prerequisiteId in topic.PrerequisiteIds)
            {
                var prerequisite = catalog.FindTopic(prerequisiteId);
                if (prerequisite is null)
                    return prerequisiteId;
                var state = progress.FirstOrDefault(item => item.TopicId == prerequisiteId);
                if (state is null || state.Stage < SkillStage.Confident)
                    return prerequisiteId;
                var nested = FindGap(prerequisite, catalog, progress, visiting);
                if (nested is not null)
                    return nested;
            }
            return null;
        }
        finally
        {
            visiting.Remove(topic.Id);
        }
    }

    private static double CalculateRetention(IReadOnlyList<TaskAttempt> history, DateTime utcNow)
    {
        var last = history[^1].CreatedUtc;
        var days = Math.Max(0, (utcNow - last).TotalDays);
        var recency = Math.Clamp(1 - days / 30.0, 0, 1);
        var previousCorrect = history.Take(history.Count - 1).Count(attempt => attempt.IsCorrect);
        var confirmation = history.Count <= 1 ? 0 : previousCorrect / (double)(history.Count - 1);
        return Math.Clamp(0.65 * recency + 0.35 * confirmation, 0, 1);
    }
}

public sealed record TopicPlacement(SkillStage Stage, double Mastery, double Retention, string Reason);
