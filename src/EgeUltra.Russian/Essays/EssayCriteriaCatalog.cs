namespace EgeUltra.Russian.Essays;

public sealed record EssayCriterion(string Code, string Title, string Question, string Recommendation);

public static class EssayCriteriaCatalog
{
    // These are study prompts, not a claim about a particular year's official scoring table.
    public static readonly IReadOnlyList<EssayCriterion> StudyPrompts = new[]
    {
        new EssayCriterion("K1", "Проблема и комментарий", "Сформулирована ли проблема и показано, как она раскрыта в тексте?", "Сверь формулировки с исходным текстом и заданием."),
        new EssayCriterion("K2", "Позиция", "Ясно ли выражена позиция и не подменена ли она пересказом?", "Запиши позицию одним предложением."),
        new EssayCriterion("K3", "Аргументация", "Есть ли тезис, объяснение, пример и мини-вывод?", "Проверь релевантность каждого примера."),
        new EssayCriterion("K4", "Композиция и логика", "Соблюдены ли абзацы и логические переходы?", "Проверь план и связки между частями."),
        new EssayCriterion("K5", "Качество речи", "Точны ли словоупотребление и грамматические конструкции?", "Проверь нормы и неясные места вручную."),
        new EssayCriterion("K6–K10", "Грамотность и оформление", "Проверены ли орфография, пунктуация, грамматика и речь?", "Используй локальные находки как список для ручной проверки, не как итоговый балл.")
    };
}
