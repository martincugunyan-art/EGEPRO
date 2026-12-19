using EgeUltra.Core.Content;
using EgeUltra.Core.Models;

namespace EgeUltra.Russian.Content;

public sealed partial class RussianCatalog : SubjectCatalogBase
{
    public RussianCatalog()
    {
        Material = MaterialMetadata.Authored(DateTime.UtcNow.Year);
        BuildFoundation();
        BuildExamTopics();
        BuildMainProgram();
        BuildBosses();
        AddParameterizedTasks();
        ValidateCatalog();
    }

    public override SubjectDescriptor Subject { get; } = new()
    {
        Id = SubjectId.Russian,
        Name = "Русский язык",
        ShortName = "Русский",
        ColorHex = "#A66CFF",
        Description = "От звуков и частей речи до синтаксиса, анализа текста и поэтапного сочинения."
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
            Id = "rus-boss-foundation", SubjectId = SubjectId.Russian,
            Title = "Хранитель нормы", Description = "Орфоэпия, паронимы, морфология, орфография и пунктуация.",
            TaskIds = new[] { "rus-ortoepy-1", "rus-paronyms-1", "rus-morphology-1", "rus-roots-1", "rus-punctuation-1" },
            TimeLimitSeconds = 720, MaxAttemptsPerTask = 2, PassingRatio = 0.6, XpReward = 120, UnlockTopicId = "rus-syntax"
        });
        AddBoss(new BossDefinition
        {
            Id = "rus-boss-syntax", SubjectId = SubjectId.Russian,
            Title = "Архитектор предложения", Description = "Грамматические нормы, синтаксис и сложные предложения.",
            TaskIds = new[] { "rus-norms-1", "rus-prefixes-1", "rus-syntax-1", "rus-basis-1", "rus-complex-1" },
            TimeLimitSeconds = 900, MaxAttemptsPerTask = 2, PassingRatio = 0.6, XpReward = 180, UnlockTopicId = "rus-text"
        });
        AddBoss(new BossDefinition
        {
            Id = "rus-boss-final", SubjectId = SubjectId.Russian,
            Title = "Мастер смысла", Description = "Финальная проверка лексики, текста, выразительности и редактуры.",
            TaskIds = new[] { "rus-lexicon-1", "rus-text-1", "rus-expression-1", "rus-editing-1", "rus-argument-1" },
            TimeLimitSeconds = 1200, MaxAttemptsPerTask = 2, PassingRatio = 0.6, XpReward = 300, UnlockTopicId = "rus-essay", IsFinal = true
        });
    }
}
