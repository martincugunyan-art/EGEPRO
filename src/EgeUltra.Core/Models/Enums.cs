namespace EgeUltra.Core.Models;

public enum SubjectId
{
    Mathematics = 1,
    Russian = 2,
    Informatics = 3
}

public enum SkillStage
{
    NotStarted = 0,
    Learning = 1,
    Practicing = 2,
    Confident = 3,
    Master = 4
}

public enum Difficulty
{
    Foundation = 1,
    Basic = 2,
    Intermediate = 3,
    Advanced = 4,
    Exam = 5
}

public enum AnswerKind
{
    Text,
    Number,
    Choice,
    MultipleChoice,
    Code,
    ExtendedResponse
}

public enum ErrorCategory
{
    TheoryGap,
    MisreadCondition,
    WrongMethod,
    Calculation,
    Logic,
    Programming,
    Carelessness,
    Formatting,
    TimePressure,
    Unclassified
}

public enum ErrorStatus
{
    NeedsReview,
    ReviewScheduled,
    Improving,
    Resolved
}

public enum MissionStatus
{
    Planned,
    InProgress,
    Completed,
    Skipped
}

public enum ExplanationStyle
{
    Simple,
    Analogy,
    Visualization,
    Scientific,
    Examples,
    StepByStep,
    WhyItWorks,
    Practice
}

public enum MaterialOrigin
{
    AuthoredTraining,
    UserImport,
    OfficialDemo,
    OfficialSpecification
}

public enum TutorProviderKind
{
    LocalCurriculum,
    ConnectedAi
}

public enum ThemeKind
{
    Dark,
    Light,
    HighContrast
}
