using System.Text.Json;
using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Content;
using EgeUltra.Core.Models;

namespace EgeUltra.Core.Exams;

public sealed class ExamService
{
    private readonly IContentCatalog _catalog;
    private readonly IAnswerGrader _grader;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;
    private readonly IScoreConversionProvider _conversions;
    private readonly ExamImportService _imports;

    public ExamService(IContentCatalog catalog, IAnswerGrader grader, IUnitOfWork unitOfWork, IClock clock, IScoreConversionProvider conversions, ExamImportService imports)
    {
        _catalog = catalog;
        _grader = grader;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _conversions = conversions;
        _imports = imports;
    }

    public ExamVariant CreateTrainingVariant(SubjectId subjectId, int year, int variantNumber = 1)
    {
        if (variantNumber < 1) throw new ArgumentOutOfRangeException(nameof(variantNumber));
        var subject = _catalog.GetSubject(subjectId);
        var ordered = subject.MainProgramTasks.OrderBy(task => _catalog.FindTopic(task.TopicId)?.Order ?? int.MaxValue)
            .ThenBy(task => task.Difficulty).ThenBy(task => task.Id, StringComparer.Ordinal).ToArray();
        var automatic = ordered.Where(task => !task.RequiresHumanReview).ToArray();
        var extended = ordered.Where(task => task.RequiresHumanReview).ToArray();
        var authored = automatic.Where(task => !task.IsGenerated).ToArray();
        var generated = automatic.Where(task => task.IsGenerated).ToArray();
        var generatedCount = Math.Min(2, generated.Length);
        var authoredCount = 10 - generatedCount;
        if (authored.Length < authoredCount || extended.Length < 2)
            throw new InvalidOperationException($"Subject {subjectId} does not have a complete advanced main-program variant.");
        var selected = TakeRotating(authored, variantNumber, authoredCount)
            .Concat(TakeRotating(generated, variantNumber, generatedCount))
            .Concat(TakeRotating(extended, variantNumber, 2)).ToArray();
        if (selected.Length != 12 || selected.Select(task => task.Id).Distinct(StringComparer.Ordinal).Count() != 12)
            throw new InvalidOperationException($"Subject {subjectId} produced an incomplete or duplicate main-program variant.");
        return new ExamVariant
        {
            Id = $"authored-{subjectId}-{year}-{variantNumber}",
            Title = $"Авторский тренировочный вариант {variantNumber} · {subject.Subject.ShortName}",
            SubjectId = subjectId,
            Material = MaterialMetadata.Authored(year),
            Tasks = selected,
            TimeLimitSeconds = 3600
        };
    }

    private static LearningTask[] TakeRotating(IReadOnlyList<LearningTask> tasks, int variantNumber, int count)
    {
        if (count == 0) return Array.Empty<LearningTask>();
        if (tasks.Count < count) throw new InvalidOperationException("Not enough tasks for the requested variant.");
        var offset = ((variantNumber - 1) * 3) % tasks.Count;
        return tasks.Skip(offset).Concat(tasks.Take(offset)).Take(count).ToArray();
    }

    public async Task<ExamSession> StartAsync(Guid profileId, ExamVariant variant, CancellationToken cancellationToken = default)
    {
        if (variant.Tasks.Count == 0) throw new ArgumentException("Exam variant has no tasks.", nameof(variant));
        _ = await _unitOfWork.Repository<UserProfile>().GetByIdAsync(profileId, cancellationToken)
            ?? throw new KeyNotFoundException($"Profile {profileId} was not found.");
        var attempt = new ExamAttempt
        {
            ProfileId = profileId,
            VariantId = variant.Id,
            VariantTitle = variant.Title,
            SubjectId = variant.SubjectId,
            StartedUtc = _clock.UtcNow,
            MaterialYear = variant.Material.Year,
            MaterialSource = variant.Material.Source,
            IsOfficialMaterial = variant.Material.IsOfficial,
            AnswersJson = "{}",
            ResultsJson = "[]"
        };
        await _unitOfWork.Repository<ExamAttempt>().AddAsync(attempt, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return new ExamSession { ProfileId = profileId, AttemptId = attempt.Id, Variant = variant, StartedUtc = attempt.StartedUtc };
    }

    public async Task<ExamSession> StartImportedAsync(Guid profileId, string variantKey, CancellationToken cancellationToken = default)
    {
        var variant = await _imports.GetVariantAsync(profileId, variantKey, cancellationToken)
            ?? throw new KeyNotFoundException($"Imported variant {variantKey} was not found.");
        return await StartAsync(profileId, variant, cancellationToken);
    }

    public async Task SaveAnswerAsync(ExamSession session, string taskId, string? answer, CancellationToken cancellationToken = default)
    {
        if (session.IsCompleted) throw new InvalidOperationException("Exam is already completed.");
        if (!session.Variant.Tasks.Any(task => task.Id == taskId)) throw new KeyNotFoundException(taskId);
        var attempt = await GetOwnedAttemptAsync(session, cancellationToken);
        if (attempt.CompletedUtc.HasValue) throw new InvalidOperationException("Exam attempt is already completed.");
        session.Answers[taskId] = answer ?? string.Empty;
        attempt.AnswersJson = JsonSerializer.Serialize(session.Answers);
        attempt.DurationSeconds = (int)Math.Clamp((_clock.UtcNow - session.StartedUtc).TotalSeconds, 0, int.MaxValue);
        await _unitOfWork.Repository<ExamAttempt>().UpdateAsync(attempt, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<ExamCompletionResult> FinishAsync(ExamSession session, CancellationToken cancellationToken = default)
    {
        if (session.IsCompleted) throw new InvalidOperationException("Exam is already completed.");
        var attempt = await GetOwnedAttemptAsync(session, cancellationToken);
        if (attempt.CompletedUtc.HasValue) throw new InvalidOperationException("Exam attempt is already completed.");
        var results = new List<ExamQuestionResult>();
        foreach (var task in session.Variant.Tasks)
        {
            session.Answers.TryGetValue(task.Id, out var answer);
            var grade = _grader.Grade(task, answer);
            var maxPoints = Math.Max(1, task.ScoreWeight);
            var awarded = grade.IsCorrect && !grade.RequiresHumanReview ? maxPoints : 0;
            results.Add(new ExamQuestionResult(task.Id, answer ?? string.Empty, grade.IsCorrect, grade.RequiresHumanReview,
                awarded, maxPoints, grade.RequiresHumanReview ? "Требуется проверка по критериям; автопроверка не выставляет баллы." : grade.Feedback)
            {
                Prompt = task.Prompt,
                CorrectAnswer = task.CorrectAnswer,
                Explanation = task.Explanation,
                SolutionSteps = task.SolutionSteps.ToArray()
            });
        }
        var primary = results.Sum(result => result.AwardedPoints);
        var maxPrimary = results.Sum(result => result.MaxPoints);
        var conversion = session.Variant.IsOfficial ? _conversions.Get(session.Variant.SubjectId, session.Variant.Material.Year) : null;
        var testScore = conversion?.Convert(primary);
        attempt.CompletedUtc = _clock.UtcNow;
        attempt.DurationSeconds = (int)Math.Clamp((_clock.UtcNow - session.StartedUtc).TotalSeconds, 0, int.MaxValue);
        attempt.PrimaryScore = primary;
        attempt.TestScore = testScore;
        attempt.AnswersJson = JsonSerializer.Serialize(session.Answers);
        attempt.ResultsJson = JsonSerializer.Serialize(results);
        await _unitOfWork.Repository<ExamAttempt>().UpdateAsync(attempt, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        session.IsCompleted = true;
        var warning = !session.Variant.IsOfficial
            ? "Это авторский/импортированный тренировочный вариант, не официальная демоверсия. Тестовый балл не вычисляется без подходящей официальной таблицы."
            : testScore is null
                ? "Материал помечен как официальный при импорте, но таблица перевода баллов для этого года не загружена. Проверь источник и импортируй таблицу."
                : "Развёрнутые ответы требуют проверки по критериям; итог не является гарантированной экспертной оценкой.";
        return new ExamCompletionResult(session.AttemptId, primary, maxPrimary, testScore,
            session.Answers.Values.Count(value => !string.IsNullOrWhiteSpace(value)), session.Variant.Tasks.Count, results, warning);
    }

    private async Task<ExamAttempt> GetOwnedAttemptAsync(ExamSession session, CancellationToken cancellationToken)
    {
        var attempt = await _unitOfWork.Repository<ExamAttempt>().GetByIdAsync(session.AttemptId, cancellationToken)
            ?? throw new KeyNotFoundException("Exam attempt was not found.");
        if (attempt.ProfileId != session.ProfileId)
            throw new UnauthorizedAccessException("The exam attempt belongs to another profile.");
        return attempt;
    }
}
