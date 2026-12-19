using EgeUltra.Core.Content;
using EgeUltra.Core.Models;

namespace EgeUltra.Mathematics.Content;

public sealed partial class MathematicsCatalog : SubjectCatalogBase
{
    public MathematicsCatalog()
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
        Id = SubjectId.Mathematics,
        Name = "Профильная математика",
        ShortName = "Математика",
        ColorHex = "#4D7CFE",
        Description = "От арифметики и дробей до производной, геометрии, параметров и развёрнутых решений."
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
            Id = "math-boss-foundation",
            SubjectId = SubjectId.Mathematics,
            Title = "Хранитель фундамента",
            Description = "Пять заданий на арифметику, дроби, проценты, степени и уравнения.",
            TaskIds = new[] { "math-arithmetic-1", "math-fractions-1", "math-percent-1", "math-powers-1", "math-equations-1" },
            TimeLimitSeconds = 600,
            MaxAttemptsPerTask = 2,
            PassingRatio = 0.6,
            XpReward = 120,
            UnlockTopicId = "math-functions"
        });
        AddBoss(new BossDefinition
        {
            Id = "math-boss-analysis",
            SubjectId = SubjectId.Mathematics,
            Title = "Страж производной",
            Description = "Контрольная битва по вычислениям, тригонометрии, логарифмам и производной.",
            TaskIds = new[] { "math-calculation-1", "math-trig-1", "math-log-1", "math-derivative-1", "math-derivative-2" },
            TimeLimitSeconds = 900,
            MaxAttemptsPerTask = 2,
            PassingRatio = 0.6,
            XpReward = 180,
            UnlockTopicId = "math-antiderivative"
        });
        AddBoss(new BossDefinition
        {
            Id = "math-boss-final",
            SubjectId = SubjectId.Mathematics,
            Title = "Архитектор 80+",
            Description = "Финальное испытание: геометрия, экономика, параметры и теория чисел.",
            TaskIds = new[] { "math-planimetry-1", "math-stereometry-1", "math-economic-1", "math-parameters-1", "math-number-1" },
            TimeLimitSeconds = 1200,
            MaxAttemptsPerTask = 2,
            PassingRatio = 0.6,
            XpReward = 300,
            UnlockTopicId = "math-extended",
            IsFinal = true
        });
    }
}
