using System.Text.Json;
using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Content;
using EgeUltra.Core.Models;
using EgeUltra.Progression.Bosses;

namespace EgeUltra.Adaptive.Services;

public sealed class BossSession
{
    public required Guid ProfileId { get; init; }
    public required BossDefinition Definition { get; init; }
    public required IReadOnlyList<LearningTask> Tasks { get; init; }
    public DateTime StartedUtc { get; init; }
    public int CurrentIndex { get; set; }
    public int Score { get; set; }
    public int AttemptsUsed { get; set; }
    public Dictionary<string, int> AttemptsByTask { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, string> Answers { get; } = new(StringComparer.Ordinal);
    public HashSet<string> ScoredTasks { get; } = new(StringComparer.Ordinal);
    public List<GradeResult> Grades { get; } = new();
    public bool IsCompleted { get; set; }
    public LearningTask? CurrentTask => IsCompleted || CurrentIndex >= Tasks.Count ? null : Tasks[CurrentIndex];
    public int RemainingSeconds(DateTime utcNow) => BossMath.RemainingSeconds(StartedUtc, Definition.TimeLimitSeconds, utcNow);
}

public sealed record BossSubmissionResult(
    GradeResult Grade,
    bool IsCompleted,
    bool Passed,
    int Score,
    int MaxScore,
    int RemainingSeconds,
    int AwardedXp,
    string? RecommendedTopicId,
    string Message,
    int AwardedCoins = 0);

public sealed class BossEngine
{
    private readonly IContentCatalog _catalog;
    private readonly IAnswerGrader _grader;
    private readonly IUnitOfWork _unitOfWork;
    private readonly LearningOrchestrator _orchestrator;
    private readonly IProgressionService _progression;
    private readonly IClock _clock;

    public BossEngine(IContentCatalog catalog, IAnswerGrader grader, IUnitOfWork unitOfWork, LearningOrchestrator orchestrator, IProgressionService progression, IClock clock)
    {
        _catalog = catalog;
        _grader = grader;
        _unitOfWork = unitOfWork;
        _orchestrator = orchestrator;
        _progression = progression;
        _clock = clock;
    }

    public BossSession Start(Guid profileId, string bossId)
    {
        var definition = _catalog.FindBoss(bossId) ?? throw new KeyNotFoundException($"Boss {bossId} was not found.");
        var tasks = definition.TaskIds.Select(id => _catalog.FindTask(id) ?? throw new KeyNotFoundException($"Task {id} was not found.")).ToArray();
        if (tasks.Length is < 5 or > 10)
            throw new InvalidOperationException("A boss battle requires 5–10 tasks.");
        return new BossSession
        {
            ProfileId = profileId,
            Definition = definition,
            Tasks = tasks,
            StartedUtc = _clock.UtcNow
        };
    }

    public async Task<BossSubmissionResult> SubmitAsync(BossSession session, string? answer, int seconds, CancellationToken cancellationToken = default)
    {
        if (session.IsCompleted)
            throw new InvalidOperationException("The battle is already completed.");
        if (session.CurrentIndex >= session.Tasks.Count)
            return await FinishAsync(session, timedOut: false, cancellationToken);
        if (session.RemainingSeconds(_clock.UtcNow) <= 0)
            return await FinishAsync(session, timedOut: true, cancellationToken);
        var task = session.CurrentTask ?? throw new InvalidOperationException("There is no current task.");
        var attemptNumber = session.AttemptsByTask.GetValueOrDefault(task.Id) + 1;
        if (attemptNumber > session.Definition.MaxAttemptsPerTask)
        {
            session.CurrentIndex++;
            if (session.CurrentIndex >= session.Tasks.Count)
                return await FinishAsync(session, timedOut: false, cancellationToken);
            return new BossSubmissionResult(new GradeResult(false, string.Empty, "Попытки для задания закончились; ошибка сохранена."), false, false,
                session.Score, session.Tasks.Count, session.RemainingSeconds(_clock.UtcNow), 0, task.TopicId, "Переходим к следующему заданию без блокировки обучения.");
        }

        session.AttemptsByTask[task.Id] = attemptNumber;
        session.AttemptsUsed++;
        session.Answers[task.Id] = answer ?? string.Empty;
        var grade = _grader.Grade(task, answer);
        session.Grades.Add(grade);
        // Every boss answer also enters the normal learning record, so errors and mastery stay consistent.
        var learning = await _orchestrator.SubmitAnswerAsync(session.ProfileId, task.Id, answer, seconds, 0, cancellationToken);
        if (grade.IsCorrect && session.ScoredTasks.Add(task.Id))
            session.Score++;
        if (grade.IsCorrect || attemptNumber >= session.Definition.MaxAttemptsPerTask)
            session.CurrentIndex++;

        if (session.CurrentIndex >= session.Tasks.Count)
            return await FinishAsync(session, timedOut: false, cancellationToken);
        return new BossSubmissionResult(grade, false, false, session.Score, session.Tasks.Count,
            session.RemainingSeconds(_clock.UtcNow), learning.AwardedXp, learning.RecommendedTopicId,
            grade.IsCorrect ? "Удар по боссу засчитан. Следующее задание." : "Есть попытка или разбор: ошибка сохранена в книгу, обучение не блокируется.",
            learning.AwardedCoins);
    }

    public async Task<BossSubmissionResult> FinishAsync(BossSession session, bool timedOut, CancellationToken cancellationToken = default)
    {
        if (session.IsCompleted)
            return new BossSubmissionResult(new GradeResult(true, string.Empty, "Битва уже завершена."), true,
                session.Score / (double)Math.Max(1, session.Tasks.Count) >= session.Definition.PassingRatio,
                session.Score, session.Tasks.Count, 0, 0, null, "Результат уже сохранён.");
        session.IsCompleted = true;
        var passed = BossMath.IsPassed(session.Score, session.Tasks.Count, session.Definition.PassingRatio);
        var battle = new BossBattle
        {
            ProfileId = session.ProfileId,
            BossId = session.Definition.Id,
            SubjectId = session.Definition.SubjectId,
            StartedUtc = session.StartedUtc,
            CompletedUtc = _clock.UtcNow,
            Score = session.Score,
            MaxScore = session.Tasks.Count,
            Passed = passed,
            AttemptsUsed = session.AttemptsUsed,
            AnswersJson = JsonSerializer.Serialize(session.Answers)
        };
        await _unitOfWork.Repository<BossBattle>().AddAsync(battle, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        var xp = passed ? await _progression.AwardBossAsync(session.ProfileId, session.Definition.Id, session.Definition.XpReward, cancellationToken) : new XpAwardResult(0, 0, 0, false, Array.Empty<string>());
        battle.XpAwarded = xp.AwardedXp;
        await _unitOfWork.Repository<BossBattle>().UpdateAsync(battle, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        var recommendation = passed ? session.Definition.UnlockTopicId : session.Tasks.FirstOrDefault()?.TopicId;
        var message = timedOut ? "Время вышло. Результат сохранён; разберём ошибки и попробуем снова без штрафа."
            : passed ? "Босс побеждён! Новая тема открыта, награда начислена один раз."
            : "Босс пока не побеждён. Посмотри разбор ошибок и повтори похожие задания — продолжить обучение можно сразу.";
        return new BossSubmissionResult(new GradeResult(passed, string.Empty, message), true, passed,
            session.Score, session.Tasks.Count, session.RemainingSeconds(_clock.UtcNow), xp.AwardedXp, recommendation, message, xp.AwardedCoins);
    }
}
