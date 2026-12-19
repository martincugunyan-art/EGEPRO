using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Content;
using EgeUltra.Core.Models;

namespace EgeUltra.Core.Services;

public sealed class CompositeContentCatalog : IContentCatalog
{
    private readonly IReadOnlyDictionary<SubjectId, ISubjectCatalog> _subjects;
    private readonly IReadOnlyDictionary<string, LearningTopic> _topics;
    private readonly IReadOnlyDictionary<string, LearningTask> _tasks;
    private readonly IReadOnlyDictionary<string, BossDefinition> _bosses;

    public CompositeContentCatalog(IEnumerable<ISubjectCatalog> catalogs)
    {
        var materialized = catalogs.ToArray();
        if (materialized.Length == 0)
            throw new ArgumentException("At least one subject catalog is required.", nameof(catalogs));

        _subjects = materialized.ToDictionary(catalog => catalog.Subject.Id);
        Subjects = materialized;
        _topics = materialized.SelectMany(catalog => catalog.Topics).ToDictionary(topic => topic.Id, StringComparer.Ordinal);
        _tasks = materialized.SelectMany(catalog => catalog.Tasks).ToDictionary(task => task.Id, StringComparer.Ordinal);
        _bosses = materialized.SelectMany(catalog => catalog.Bosses).ToDictionary(boss => boss.Id, StringComparer.Ordinal);
    }

    public IReadOnlyList<ISubjectCatalog> Subjects { get; }

    public ISubjectCatalog GetSubject(SubjectId subjectId) =>
        _subjects.TryGetValue(subjectId, out var subject)
            ? subject
            : throw new KeyNotFoundException($"Subject {subjectId} is not registered.");

    public LearningTopic? FindTopic(string topicId) =>
        _topics.TryGetValue(topicId, out var topic) ? topic : null;

    public LearningTask? FindTask(string taskId) =>
        _tasks.TryGetValue(taskId, out var task) ? task : null;

    public BossDefinition? FindBoss(string bossId) =>
        _bosses.TryGetValue(bossId, out var boss) ? boss : null;

    public IReadOnlyList<LearningTask> GetTasks(string topicId) =>
        _tasks.Values.Where(task => task.TopicId == topicId)
            .OrderBy(task => task.Difficulty)
            .ThenBy(task => task.Id, StringComparer.Ordinal)
            .ToArray();

    public IReadOnlyList<LearningTask> GetMainProgramTasks(string topicId) =>
        GetTasks(topicId).Where(task => task.IsMainProgram).ToArray();

    public IReadOnlyList<LearningTopic> GetTopics(SubjectId subjectId) =>
        GetSubject(subjectId).Topics.OrderBy(topic => topic.Order).ToArray();
}
