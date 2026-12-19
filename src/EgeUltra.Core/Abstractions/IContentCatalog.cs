using EgeUltra.Core.Content;
using EgeUltra.Core.Models;

namespace EgeUltra.Core.Abstractions;

public interface ISubjectCatalog
{
    SubjectDescriptor Subject { get; }
    IReadOnlyList<LearningTopic> Topics { get; }
    IReadOnlyList<LearningTask> Tasks { get; }
    IReadOnlyList<LearningTask> MainProgramTasks { get; }
    IReadOnlyList<BossDefinition> Bosses { get; }
    MaterialMetadata Material { get; }
}

public interface IContentCatalog
{
    IReadOnlyList<ISubjectCatalog> Subjects { get; }
    ISubjectCatalog GetSubject(SubjectId subjectId);
    LearningTopic? FindTopic(string topicId);
    LearningTask? FindTask(string taskId);
    BossDefinition? FindBoss(string bossId);
    IReadOnlyList<LearningTask> GetTasks(string topicId);
    IReadOnlyList<LearningTask> GetMainProgramTasks(string topicId);
    IReadOnlyList<LearningTopic> GetTopics(SubjectId subjectId);
}
