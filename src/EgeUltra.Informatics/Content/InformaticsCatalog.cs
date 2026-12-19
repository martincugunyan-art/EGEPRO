using EgeUltra.Core.Content;
using EgeUltra.Core.Models;

namespace EgeUltra.Informatics.Content;

public sealed partial class InformaticsCatalog : SubjectCatalogBase
{
    public InformaticsCatalog()
    {
        Material = MaterialMetadata.Authored(DateTime.UtcNow.Year);
        BuildFoundation();
        BuildProgrammingPath();
        BuildExamTopics();
        BuildMainProgram();
        BuildBosses();
        AddParameterizedTasks();
        ValidateCatalog();
    }

    public override SubjectDescriptor Subject { get; } = new()
    {
        Id = SubjectId.Informatics,
        Name = "Информатика",
        ShortName = "Информатика",
        ColorHex = "#36C5F0",
        Description = "От информации и двоичного кода до алгоритмов, Python, графов и работы с файлами."
    };

    private void AddLearningTopic(string id, string title, string summary, string code, int order, string[] prerequisites, TopicContent content) =>
        AddTopic(MakeTopic(id, title, summary, code, order, prerequisites, content));

    private void AddLearningTask(string id, string topicId, string prompt, string answer, Difficulty difficulty,
        string hint, string explanation, AnswerKind kind = AnswerKind.Text, string[]? accepted = null,
        string[]? choices = null, string[]? steps = null, int xp = 10, int seconds = 120,
        bool mainProgram = false, int scoreWeight = 1) =>
        AddTask(MakeTask(id, topicId, prompt, answer, difficulty, hint, explanation, kind, accepted, choices, steps, xp, seconds, mainProgram, scoreWeight));

    private static TopicContent C(string simple, string analogy, string visual, string scientific,
        string easy, string medium, string exam, string practice, string why, string[] steps, string[] mistakes) =>
        MakeContent(simple, analogy, visual, scientific, easy, medium, exam, practice, why, steps, mistakes);

    private void BuildBosses()
    {
        AddBoss(new BossDefinition
        {
            Id = "info-boss-data", SubjectId = SubjectId.Informatics,
            Title = "Хранитель данных", Description = "Кодирование, системы счисления, логика и сети.",
            TaskIds = new[] { "info-coding-1", "info-binary-1", "info-number-1", "info-logic-1", "info-network-1" },
            TimeLimitSeconds = 720, MaxAttemptsPerTask = 2, PassingRatio = 0.6, XpReward = 120, UnlockTopicId = "info-variables"
        });
        AddBoss(new BossDefinition
        {
            Id = "info-boss-python", SubjectId = SubjectId.Informatics,
            Title = "Повелитель циклов", Description = "Переменные, условия, циклы, списки и функции Python.",
            TaskIds = new[] { "info-variables-1", "info-conditions-1", "info-loops-1", "info-lists-1", "info-functions-1" },
            TimeLimitSeconds = 900, MaxAttemptsPerTask = 2, PassingRatio = 0.6, XpReward = 180, UnlockTopicId = "info-recursion"
        });
        AddBoss(new BossDefinition
        {
            Id = "info-boss-final", SubjectId = SubjectId.Informatics,
            Title = "Архитектор алгоритмов", Description = "Финал: рекурсия, графы, сортировка, поиск и файлы.",
            TaskIds = new[] { "info-recursion-1", "info-graphs-1", "info-sorting-1", "info-search-1", "info-files-1" },
            TimeLimitSeconds = 1200, MaxAttemptsPerTask = 2, PassingRatio = 0.6, XpReward = 300, UnlockTopicId = "info-algorithms", IsFinal = true
        });
    }
}
