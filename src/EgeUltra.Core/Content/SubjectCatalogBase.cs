using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Models;

namespace EgeUltra.Core.Content;

public abstract class SubjectCatalogBase : ISubjectCatalog
{
    private readonly List<LearningTopic> _topics = new();
    private readonly List<LearningTask> _tasks = new();
    private readonly List<BossDefinition> _bosses = new();

    public abstract SubjectDescriptor Subject { get; }
    public IReadOnlyList<LearningTopic> Topics => _topics;
    public IReadOnlyList<LearningTask> Tasks => _tasks;
    public IReadOnlyList<LearningTask> MainProgramTasks => _tasks.Where(task => task.IsMainProgram).ToArray();
    public IReadOnlyList<BossDefinition> Bosses => _bosses;
    public MaterialMetadata Material { get; protected set; } = MaterialMetadata.Authored(DateTime.UtcNow.Year);

    protected void AddTopic(LearningTopic topic)
    {
        if (topic.SubjectId != Subject.Id)
            throw new InvalidOperationException($"Topic {topic.Id} belongs to another subject.");
        _topics.Add(topic);
    }

    protected void AddTask(LearningTask task)
    {
        if (task.SubjectId != Subject.Id)
            throw new InvalidOperationException($"Task {task.Id} belongs to another subject.");
        _tasks.Add(task);
    }

    protected void AddBoss(BossDefinition boss) => _bosses.Add(boss);

    protected void AddParameterizedTasks()
    {
        var generator = new ParameterizedTaskGenerator();
        foreach (var topic in _topics.ToArray())
        {
            foreach (var task in generator.Generate(topic, Material)) AddTask(task);
        }
    }

    protected LearningTopic MakeTopic(string id, string title, string summary, string examCode, int order,
        string[] prerequisites, TopicContent content) => new()
    {
        Id = id,
        SubjectId = Subject.Id,
        Title = title,
        Summary = summary,
        ExamCode = examCode,
        Order = order,
        PrerequisiteIds = prerequisites,
        Content = content
    };

    protected LearningTask MakeTask(string id, string topicId, string prompt, string correctAnswer,
        Difficulty difficulty, string hint, string explanation, AnswerKind answerKind = AnswerKind.Text,
        string[]? acceptedAnswers = null, string[]? choices = null, string[]? solutionSteps = null,
        int xpReward = 10, int estimatedSeconds = 120, bool mainProgram = false, int scoreWeight = 1) => new()
    {
        Id = id,
        TopicId = topicId,
        SubjectId = Subject.Id,
        Prompt = prompt,
        CorrectAnswer = correctAnswer,
        Difficulty = difficulty,
        Hint = hint,
        Explanation = explanation,
        AnswerKind = answerKind,
        AcceptedAnswers = acceptedAnswers ?? Array.Empty<string>(),
        Choices = choices ?? Array.Empty<string>(),
        SolutionSteps = solutionSteps ?? Array.Empty<string>(),
        XpReward = xpReward,
        EstimatedSeconds = estimatedSeconds,
        ScoreWeight = scoreWeight,
        IsMainProgram = mainProgram,
        MaterialOrigin = Material.Origin,
        MaterialSource = Material.Source,
        Metadata = Material
    };

    protected static TopicContent MakeContent(string simple, string analogy, string visualization,
        string scientific, string simpleExample, string mediumExample, string examExample,
        string practice, string why, string[] steps, string[] mistakes) => new(
        simple, analogy, visualization, scientific, simpleExample, mediumExample, examExample,
        practice, mistakes, steps, why);

    protected void ValidateCatalog()
    {
        EnsureUnique(_topics.Select(topic => topic.Id), "topic");
        EnsureUnique(_tasks.Select(task => task.Id), "task");
        EnsureUnique(_bosses.Select(boss => boss.Id), "boss");

        var topicIds = _topics.Select(topic => topic.Id).ToHashSet(StringComparer.Ordinal);
        var taskIds = _tasks.Select(task => task.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var topic in _topics)
        {
            foreach (var prerequisite in topic.PrerequisiteIds)
            {
                if (!topicIds.Contains(prerequisite))
                    throw new InvalidOperationException($"Unknown prerequisite {prerequisite} in {topic.Id}.");
            }
        }

        foreach (var task in _tasks)
        {
            if (!topicIds.Contains(task.TopicId))
                throw new InvalidOperationException($"Unknown topic {task.TopicId} in {task.Id}.");
            if (task.Metadata.Year is < 2000 or > 2100 || string.IsNullOrWhiteSpace(task.Metadata.Source) ||
                string.IsNullOrWhiteSpace(task.Metadata.SpecificationVersion))
                throw new InvalidOperationException($"Task {task.Id} has incomplete material metadata.");
            if (task.IsMainProgram && (task.Difficulty is not (Difficulty.Advanced or Difficulty.Exam) ||
                task.SolutionSteps.Count < 3 || task.EstimatedSeconds < 180 || task.ScoreWeight < 2))
                throw new InvalidOperationException($"Main-program task {task.Id} lacks advanced difficulty, detailed steps, time or score weight.");
        }

        if (MainProgramTasks.Count < 12 || MainProgramTasks.Count(task => task.RequiresHumanReview) < 2)
            throw new InvalidOperationException($"Subject {Subject.Id} needs at least 12 main-program tasks and two reviewed responses.");

        foreach (var boss in _bosses)
        {
            if (boss.TaskIds.Count is < 5 or > 10)
                throw new InvalidOperationException($"Boss {boss.Id} must contain 5–10 tasks.");
            if (boss.TaskIds.Any(taskId => !taskIds.Contains(taskId)))
                throw new InvalidOperationException($"Boss {boss.Id} contains an unknown task.");
        }
    }

    private static void EnsureUnique(IEnumerable<string> values, string kind)
    {
        var duplicate = values.GroupBy(value => value, StringComparer.Ordinal).FirstOrDefault(group => group.Count() > 1);
        if (duplicate is not null)
            throw new InvalidOperationException($"Duplicate {kind} id: {duplicate.Key}.");
    }
}
