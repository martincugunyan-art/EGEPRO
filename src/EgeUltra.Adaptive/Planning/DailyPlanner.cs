using EgeUltra.Adaptive.Placement;
using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Content;
using EgeUltra.Core.Models;

namespace EgeUltra.Adaptive.Planning;

public sealed record DailyPlan(DateOnly Date, int TotalMinutes, IReadOnlyList<StudyMission> Missions)
{
    public int RemainingMinutes => Missions.Where(mission => mission.Status != MissionStatus.Completed).Sum(mission => mission.PlannedMinutes);
}

public sealed class DailyPlanner
{
    public static readonly int[] AllowedWorkloads = { 30, 45, 60, 90, 120, 180 };
    private readonly IUnitOfWork _unitOfWork;
    private readonly IContentCatalog _catalog;
    private readonly IClock _clock;
    private readonly PlacementEngine _placement;

    public DailyPlanner(IUnitOfWork unitOfWork, IContentCatalog catalog, IClock clock, PlacementEngine placement)
    {
        _unitOfWork = unitOfWork;
        _catalog = catalog;
        _clock = clock;
        _placement = placement;
    }

    public async Task<DailyPlan> GetOrCreatePlanAsync(Guid profileId, int availableMinutes, CancellationToken cancellationToken = default)
    {
        ValidateWorkload(availableMinutes);
        var profile = await _unitOfWork.Repository<UserProfile>().GetByIdAsync(profileId, cancellationToken)
            ?? throw new KeyNotFoundException($"Profile {profileId} was not found.");
        var today = _clock.Today;
        var repository = _unitOfWork.Repository<StudyMission>();
        var existing = (await repository.GetAllAsync(cancellationToken))
            .Where(mission => mission.ProfileId == profileId && DateOnly.FromDateTime(mission.PlanDate) == today)
            .OrderBy(mission => mission.SortOrder).ToArray();
        if (existing.Length > 0)
            return new DailyPlan(today, existing.Sum(mission => mission.PlannedMinutes), existing);

        profile.DailyMinutes = availableMinutes;
        await _unitOfWork.Repository<UserProfile>().UpdateAsync(profile, cancellationToken);
        var progress = (await _unitOfWork.Repository<TopicProgress>().GetAllAsync(cancellationToken))
            .Where(item => item.ProfileId == profileId).ToArray();
        var errors = (await _unitOfWork.Repository<ErrorEntry>().GetAllAsync(cancellationToken))
            .Where(item => item.ProfileId == profileId && item.Status != ErrorStatus.Resolved)
            .OrderBy(item => item.NextReviewUtc ?? DateTime.MaxValue).ToArray();
        var slices = BuildSlices(profile, availableMinutes, progress, errors);
        var missions = new List<StudyMission>();
        for (var index = 0; index < slices.Count; index++)
        {
            var slice = slices[index];
            var mission = new StudyMission
            {
                ProfileId = profileId,
                PlanDate = today.ToDateTime(TimeOnly.MinValue),
                SubjectId = slice.SubjectId,
                TopicId = slice.TopicId,
                Title = slice.Title,
                Description = slice.Description,
                Goal = slice.Goal,
                PlannedMinutes = slice.Minutes,
                TaskCount = Math.Max(1, slice.Minutes / 5),
                XpReward = Math.Max(5, slice.Minutes / 3),
                SortOrder = index,
                CreatedUtc = _clock.UtcNow
            };
            missions.Add(mission);
            await repository.AddAsync(mission, cancellationToken);
            await _unitOfWork.Repository<CalendarEntry>().AddAsync(new CalendarEntry
            {
                ProfileId = profileId,
                ScheduledDate = mission.PlanDate,
                Title = mission.Title,
                SubjectId = mission.SubjectId,
                TopicId = mission.TopicId,
                MissionId = mission.Id,
                PlannedMinutes = mission.PlannedMinutes,
                IsCustom = false
            }, cancellationToken);
        }
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return new DailyPlan(today, availableMinutes, missions);
    }

    public async Task<DailyPlan> RegenerateAsync(Guid profileId, int availableMinutes, CancellationToken cancellationToken = default)
    {
        ValidateWorkload(availableMinutes);
        var repository = _unitOfWork.Repository<StudyMission>();
        var today = _clock.Today;
        var old = (await repository.GetAllAsync(cancellationToken))
            .Where(mission => mission.ProfileId == profileId && DateOnly.FromDateTime(mission.PlanDate) == today && mission.CompletedTaskCount == 0)
            .ToArray();
        foreach (var mission in old)
            await repository.DeleteAsync(mission, cancellationToken);
        var calendar = _unitOfWork.Repository<CalendarEntry>();
        var oldCalendar = (await calendar.GetAllAsync(cancellationToken))
            .Where(entry => entry.ProfileId == profileId && entry.MissionId.HasValue && old.Any(mission => mission.Id == entry.MissionId.Value))
            .ToArray();
        foreach (var entry in oldCalendar)
            await calendar.DeleteAsync(entry, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return await GetOrCreatePlanAsync(profileId, availableMinutes, cancellationToken);
    }

    private List<PlanSlice> BuildSlices(UserProfile profile, int minutes, IReadOnlyCollection<TopicProgress> progress, IReadOnlyList<ErrorEntry> errors)
    {
        var reviewMinutes = Math.Max(5, (int)Math.Round(minutes * 0.15));
        var challengeMinutes = Math.Max(5, (int)Math.Round(minutes * 0.15));
        var learningMinutes = Math.Max(10, minutes - reviewMinutes - challengeMinutes);
        // Keep the total exact even for the smallest allowed workload.
        if (learningMinutes + reviewMinutes + challengeMinutes > minutes)
        {
            reviewMinutes = Math.Max(5, minutes / 5);
            challengeMinutes = Math.Max(5, minutes / 5);
            learningMinutes = minutes - reviewMinutes - challengeMinutes;
        }

        var subjectWeights = Enum.GetValues<SubjectId>().ToDictionary(
            subject => subject,
            subject => CalculateWeight(subject, profile, progress));
        var allocations = Allocate(learningMinutes, subjectWeights);
        var slices = new List<PlanSlice>();
        foreach (var subject in Enum.GetValues<SubjectId>())
        {
            var topic = SelectTopic(subject, progress);
            var allocated = allocations[subject];
            if (allocated <= 0 || topic is null)
                continue;
            slices.Add(new PlanSlice(subject, topic.Id, $"{GetSubjectName(subject)}: {topic.Title}",
                topic.Summary, $"Освоить тему и решить не менее {Math.Max(1, allocated / 5)} заданий с разбором.", allocated));
        }

        var review = errors.FirstOrDefault();
        var reviewTopic = review is null ? null : _catalog.FindTopic(review.TopicId);
        slices.Add(new PlanSlice(review?.SubjectId, reviewTopic?.Id ?? string.Empty,
            "Повторение: книга ошибок",
            review is null ? "Повтори пройденный материал по интервальному графику 1, 3, 7, 14 и 30 дней." : $"Разбери ошибку: {review.Prompt}",
            "Исправь ошибку и объясни правильный метод своими словами.", reviewMinutes));

        var challengeSubject = subjectWeights.OrderByDescending(pair => pair.Value).First().Key;
        var challengeTopic = SelectTopic(challengeSubject, progress, preferAdvanced: true);
        slices.Add(new PlanSlice(challengeSubject, challengeTopic?.Id ?? string.Empty,
            "Мини-испытание",
            challengeTopic is null ? "Выбери тему и реши задание повышенной сложности." : $"Проверка самостоятельного решения: {challengeTopic.Title}",
            "Реши без подсказки, затем сравни рассуждение с разбором.", challengeMinutes));
        return slices.Where(slice => slice.Minutes > 0).ToList();
    }

    private LearningTopic? SelectTopic(SubjectId subject, IReadOnlyCollection<TopicProgress> progress, bool preferAdvanced = false)
    {
        var topics = _catalog.GetTopics(subject);
        if (topics.Count == 0) return null;
        if (preferAdvanced)
        {
            var advanced = topics.LastOrDefault(topic => topic.PrerequisiteIds.Count > 0) ?? topics.Last();
            return advanced;
        }
        return _placement.RecommendNext(subject, _catalog, progress);
    }

    private double CalculateWeight(SubjectId subject, UserProfile profile, IReadOnlyCollection<TopicProgress> progress)
    {
        var states = progress.Where(item => item.SubjectId == subject).ToArray();
        if (states.Length == 0) return 1.0;
        var weakness = states.Average(item => 1 - item.Mastery);
        var daysLeft = Math.Max(1, (profile.ExamDate.Date - _clock.Today.ToDateTime(TimeOnly.MinValue)).TotalDays);
        var urgency = Math.Clamp(180 / daysLeft, 0.5, 2.0);
        return Math.Max(0.25, weakness * urgency);
    }

    private static Dictionary<SubjectId, int> Allocate(int total, IReadOnlyDictionary<SubjectId, double> weights)
    {
        var result = Enum.GetValues<SubjectId>().ToDictionary(subject => subject, _ => 0);
        var sum = weights.Values.Sum();
        if (sum <= 0) return result;
        var remainders = new List<(SubjectId Subject, double Remainder)>();
        var assigned = 0;
        foreach (var pair in weights)
        {
            var exact = total * pair.Value / sum;
            var whole = (int)Math.Floor(exact);
            result[pair.Key] = whole;
            assigned += whole;
            remainders.Add((pair.Key, exact - whole));
        }
        foreach (var item in remainders.OrderByDescending(item => item.Remainder).Take(total - assigned))
            result[item.Subject]++;
        return result;
    }

    private static void ValidateWorkload(int minutes)
    {
        if (!AllowedWorkloads.Contains(minutes))
            throw new ArgumentOutOfRangeException(nameof(minutes), "Choose 30, 45, 60, 90, 120 or 180 minutes.");
    }

    private static string GetSubjectName(SubjectId subject) => subject switch
    {
        SubjectId.Mathematics => "Математика",
        SubjectId.Russian => "Русский язык",
        SubjectId.Informatics => "Информатика",
        _ => subject.ToString()
    };

    private sealed record PlanSlice(SubjectId? SubjectId, string TopicId, string Title, string Description, string Goal, int Minutes);
}
