using EgeUltra.Adaptive.Placement;
using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Content;
using EgeUltra.Core.Models;

namespace EgeUltra.Adaptive.Services;

public sealed record TopicAccessItem(
    LearningTopic Topic,
    TopicProgress? Progress,
    bool IsUnlocked,
    string PrerequisiteText)
{
    public double Mastery => Progress?.Mastery ?? 0;
    public SkillStage Stage => Progress?.Stage ?? SkillStage.NotStarted;
    public string StageText => Stage switch
    {
        SkillStage.NotStarted => "Не изучено",
        SkillStage.Learning => "Изучаю",
        SkillStage.Practicing => "Практикую",
        SkillStage.Confident => "Уверенно решаю",
        SkillStage.Master => "Мастер",
        _ => Stage.ToString()
    };
    public string LockText => IsUnlocked ? "Доступно" : "Сначала освоь связи";
}

public sealed class TopicAccessService
{
    private readonly IContentCatalog _catalog;
    private readonly PlacementEngine _placement;

    public TopicAccessService(IContentCatalog catalog, PlacementEngine placement)
    {
        _catalog = catalog;
        _placement = placement;
    }

    public IReadOnlyList<TopicAccessItem> GetTopics(SubjectId subjectId, Guid profileId, IReadOnlyCollection<TopicProgress> progress)
    {
        var ownProgress = progress.Where(item => item.ProfileId == profileId).ToArray();
        return _catalog.GetTopics(subjectId).Select(topic =>
        {
            var gapId = _placement.FindPrerequisiteGap(topic, _catalog, ownProgress);
            var unlocked = gapId is null;
            var prerequisiteText = topic.PrerequisiteIds.Count == 0
                ? "Фундамент · открыто с начала"
                : unlocked
                    ? "Необходимые связи освоены"
                    : "Сначала: " + (_catalog.FindTopic(gapId!)?.Title ?? gapId);
            var state = ownProgress.FirstOrDefault(item => item.TopicId == topic.Id);
            return new TopicAccessItem(topic, state, unlocked, prerequisiteText);
        }).ToArray();
    }
}
