using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Content;
using EgeUltra.Core.Learning;
using EgeUltra.Core.Models;
using EgeUltra.Core.Services;

namespace EgeUltra.AI.Local;

public sealed class LocalTutorProvider : ITutorProvider
{
    private readonly IContentCatalog _catalog;
    private readonly SuperExplainer _explainer;

    public LocalTutorProvider(IContentCatalog catalog, SuperExplainer explainer)
    {
        _catalog = catalog;
        _explainer = explainer;
    }

    public TutorProviderKind Kind => TutorProviderKind.LocalCurriculum;
    public bool IsConfigured => true;

    public Task<TutorResponse> RespondAsync(TutorRequest request, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var topic = request.TopicId is null ? FindTopicByMessage(request.Message) : _catalog.FindTopic(request.TopicId);
        if (topic is not null)
        {
            var revision = request.ConversationHistory.Count;
            var explanation = request.Style == ExplanationStyle.Practice
                ? _explainer.Explain(topic.Id, ExplanationStyle.Practice, revision)
                : _explainer.ExplainDifferently(topic.Id, request.Style, revision);
            var practice = explanation.PracticeTask is null ? string.Empty : $"\n\nПРАКТИКА\n{explanation.PracticeTask.Prompt}";
            var responseText = $"ЛОКАЛЬНЫЙ УЧЕБНЫЙ РЕЖИМ · {topic.Title}\n\n{explanation.Text}{practice}\n\nВизуализация: {explanation.Visualization}";
            return Task.FromResult(new TutorResponse(responseText, Kind, topic.Id, false,
                "Это детерминированный разбор локального курса, а не ответ подключенной языковой модели."));
        }

        var text = BuildLocalGuidance(request.Message);
        return Task.FromResult(new TutorResponse(text, Kind, null, false,
            "Локальный режим направляет по курсу; для произвольного диалогового объяснения подключи API в настройках."));
    }

    private LearningTopic? FindTopicByMessage(string message)
    {
        var normalized = AnswerGrader.Normalize(message).ToLowerInvariant();
        return _catalog.Subjects.SelectMany(subject => subject.Topics)
            .Where(topic => normalized.Contains(AnswerGrader.Normalize(topic.Title).ToLowerInvariant(), StringComparison.Ordinal) ||
                            topic.Title.Split(' ', StringSplitOptions.RemoveEmptyEntries).Any(word => word.Length > 5 && normalized.Contains(AnswerGrader.Normalize(word).ToLowerInvariant(), StringComparison.Ordinal)))
            .OrderByDescending(topic => topic.Title.Length).FirstOrDefault();
    }

    private string BuildLocalGuidance(string message)
    {
        var normalized = message.ToLowerInvariant();
        if (normalized.Contains("план") || normalized.Contains("начать"))
        {
            var topics = _catalog.Subjects.Select(subject => $"{subject.Subject.ShortName}: {_catalog.GetTopics(subject.Subject.Id).First().Title}").ToArray();
            return "ЛОКАЛЬНЫЙ ПЛАН\n1. Пройди диагностику fundamentals.\n2. Выбери нагрузку на сегодня.\n3. Начни с первых тем:\n" + string.Join("\n", topics) + "\n4. После двух подтверждающих ответов переходи к следующей теме.";
        }
        if (normalized.Contains("ошиб"))
            return "ЛОКАЛЬНАЯ ПОМОЩЬ\nОткрой «Книга ошибок»: программа сохранит условие, твой ответ, правильный ответ и причину. Повторения назначаются через 1, 3, 7, 14 и 30 дней. Одна ошибка не считается окончательным доказательством незнания.";
        if (normalized.Contains("код") || normalized.Contains("python"))
            return "ЛОКАЛЬНАЯ ПОМОЩЬ\nОткрой Python Code Lab. Начни с примеров «Переменные», «Условия» и «Циклы», запусти код в отдельном процессе и проследи таблицу значений. По умолчанию файлы и сеть запрещены политикой запуска.";
        return "ЛОКАЛЬНАЯ ПОМОЩЬ\nЯ могу объяснить тему из встроенного курса, показать примеры и дать практику. Выбери предмет и тему в разделе «Обучение» или напиши точное название темы. Для свободного диалога нужен подключенный AI API.";
    }
}
