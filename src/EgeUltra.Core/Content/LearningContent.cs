using EgeUltra.Core.Models;

namespace EgeUltra.Core.Content;

public sealed record TopicContent(
    string SimpleExplanation,
    string Analogy,
    string Visualization,
    string ScientificExplanation,
    string SimpleExample,
    string MediumExample,
    string ExamExample,
    string PracticePrompt,
    IReadOnlyList<string> CommonMistakes,
    IReadOnlyList<string> StepByStep,
    string WhyItWorks)
{
    public string GetExplanation(ExplanationStyle style) => style switch
    {
        ExplanationStyle.Simple => SimpleExplanation,
        ExplanationStyle.Analogy => Analogy,
        ExplanationStyle.Visualization => Visualization,
        ExplanationStyle.Scientific => ScientificExplanation,
        ExplanationStyle.Examples => $"ПРОСТОЙ ПРИМЕР\n{SimpleExample}\n\nСРЕДНИЙ УРОВЕНЬ\n{MediumExample}\n\nЭКЗАМЕНАЦИОННЫЙ УРОВЕНЬ\n{ExamExample}",
        ExplanationStyle.StepByStep => string.Join("\n", StepByStep.Select((step, index) => $"{index + 1}. {step}")),
        ExplanationStyle.WhyItWorks => WhyItWorks,
        ExplanationStyle.Practice => PracticePrompt,
        _ => SimpleExplanation
    };
}

public sealed class LearningTopic
{
    public required string Id { get; init; }
    public required SubjectId SubjectId { get; init; }
    public required string Title { get; init; }
    public required string Summary { get; init; }
    public required string ExamCode { get; init; }
    public int Order { get; init; }
    public IReadOnlyList<string> PrerequisiteIds { get; init; } = Array.Empty<string>();
    public required TopicContent Content { get; init; }
}

public sealed class LearningTask
{
    public required string Id { get; init; }
    public required string TopicId { get; init; }
    public required SubjectId SubjectId { get; init; }
    public required string Prompt { get; init; }
    public AnswerKind AnswerKind { get; init; } = AnswerKind.Text;
    public Difficulty Difficulty { get; init; } = Difficulty.Basic;
    public string CorrectAnswer { get; init; } = string.Empty;
    public IReadOnlyList<string> AcceptedAnswers { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> Choices { get; init; } = Array.Empty<string>();
    public required string Hint { get; init; }
    public required string Explanation { get; init; }
    public IReadOnlyList<string> SolutionSteps { get; init; } = Array.Empty<string>();
    public int XpReward { get; init; } = 10;
    public int EstimatedSeconds { get; init; } = 120;
    public int ScoreWeight { get; init; } = 1;
    public MaterialOrigin MaterialOrigin { get; init; } = MaterialOrigin.AuthoredTraining;
    public string MaterialSource { get; init; } = "EGE 80+ ULTRA — авторское тренировочное задание";
    public MaterialMetadata Metadata { get; init; } = MaterialMetadata.Authored(DateTime.UtcNow.Year);
    public bool RequiresHumanReview => AnswerKind == AnswerKind.ExtendedResponse || AnswerKind == AnswerKind.Code;
    public bool IsMainProgram { get; init; }
    public bool IsGenerated { get; init; }
}

public sealed class BossDefinition
{
    public required string Id { get; init; }
    public required SubjectId SubjectId { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    public required IReadOnlyList<string> TaskIds { get; init; }
    public int TimeLimitSeconds { get; init; } = 900;
    public int MaxAttemptsPerTask { get; init; } = 2;
    public double PassingRatio { get; init; } = 0.7;
    public int XpReward { get; init; } = 150;
    public string UnlockTopicId { get; init; } = string.Empty;
    public bool IsFinal { get; init; }
}

public sealed class SubjectDescriptor
{
    public required SubjectId Id { get; init; }
    public required string Name { get; init; }
    public required string ShortName { get; init; }
    public required string ColorHex { get; init; }
    public required string Description { get; init; }
}

public sealed record MaterialMetadata(
    int Year,
    string Source,
    MaterialOrigin Origin,
    string SpecificationVersion,
    bool IsOfficial)
{
    public static MaterialMetadata Authored(int year) => new(
        year,
        "EGE 80+ ULTRA: авторский тренировочный материал, не демоверсия ФИПИ",
        MaterialOrigin.AuthoredTraining,
        "Локальный учебный курс; сверка с ФИПИ не выполнялась",
        false);
}
