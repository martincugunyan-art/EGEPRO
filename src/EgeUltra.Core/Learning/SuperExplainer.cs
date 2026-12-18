using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Content;
using EgeUltra.Core.Models;

namespace EgeUltra.Core.Learning;

public sealed class SuperExplainer
{
    private static readonly ExplanationStyle[] Alternatives =
    {
        ExplanationStyle.Simple,
        ExplanationStyle.Analogy,
        ExplanationStyle.Visualization,
        ExplanationStyle.StepByStep,
        ExplanationStyle.Examples,
        ExplanationStyle.Scientific,
        ExplanationStyle.WhyItWorks
    };

    private readonly IContentCatalog _catalog;

    public SuperExplainer(IContentCatalog catalog) => _catalog = catalog;

    public ExplanationContent Explain(string topicId, ExplanationStyle style, int alternativeIndex = 0, bool mainProgramOnly = false)
    {
        var topic = _catalog.FindTopic(topicId) ?? throw new KeyNotFoundException($"Topic {topicId} was not found.");
        var tasks = mainProgramOnly ? _catalog.GetMainProgramTasks(topicId) : _catalog.GetTasks(topicId);
        if (style == ExplanationStyle.Practice && alternativeIndex == 0)
            return new ExplanationContent(topic, ExplanationStyle.Practice, topic.Content.PracticePrompt, tasks.FirstOrDefault(), GetVisualDescription(topic));
        var selectedStyle = style;
        if (style != ExplanationStyle.Practice && alternativeIndex > 0)
            selectedStyle = Alternatives[(Array.IndexOf(Alternatives, style) + alternativeIndex + Alternatives.Length) % Alternatives.Length];
        if (selectedStyle == ExplanationStyle.Practice)
            selectedStyle = ExplanationStyle.Simple;

        var text = topic.Content.GetExplanation(selectedStyle);
        return new ExplanationContent(topic, selectedStyle, text, tasks.FirstOrDefault(), GetVisualDescription(topic));
    }

    public ExplanationContent ExplainDifferently(string topicId, ExplanationStyle currentStyle, int revision, bool mainProgramOnly = false)
    {
        var currentIndex = Array.IndexOf(Alternatives, currentStyle);
        var step = Math.Max(1, revision);
        var nextIndex = currentIndex < 0 ? step % Alternatives.Length : (currentIndex + step) % Alternatives.Length;
        return Explain(topicId, Alternatives[nextIndex], 0, mainProgramOnly);
    }

    public LearningTask GetPracticeTask(string topicId, int completedTasks = 0, bool mainProgramOnly = false)
    {
        var tasks = mainProgramOnly ? _catalog.GetMainProgramTasks(topicId) : _catalog.GetTasks(topicId);
        if (tasks.Count == 0)
            throw new InvalidOperationException($"Topic {topicId} has no practice tasks.");
        return tasks[Math.Clamp(completedTasks, 0, tasks.Count - 1)];
    }

    private static string GetVisualDescription(LearningTopic topic) =>
        $"Визуальный конспект: {topic.Content.Visualization}\nСвязанные темы: {(topic.PrerequisiteIds.Count == 0 ? "фундамент не требует предварительных тем" : string.Join(", ", topic.PrerequisiteIds))}";
}

public sealed record ExplanationContent(
    LearningTopic Topic,
    ExplanationStyle Style,
    string Text,
    LearningTask? PracticeTask,
    string Visualization);
