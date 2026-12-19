namespace EgeUltra.Progression.Rewards;

public sealed record AchievementDefinition(string Code, string Title, string Description, int Xp);

public static class AchievementCatalog
{
    public static readonly IReadOnlyList<AchievementDefinition> All = new[]
    {
        new AchievementDefinition("first-steps", "Первые шаги", "Реши первое задание", 20),
        new AchievementDefinition("hundred-tasks", "Сотня", "Выполни 100 учебных попыток", 150),
        new AchievementDefinition("first-boss", "Победитель босса", "Победи первого тематического босса", 100),
        new AchievementDefinition("week-streak", "Неделя ритма", "Занимайся семь дней подряд", 120),
        new AchievementDefinition("first-master", "Уверенный мастер", "Доведи сложную тему до стадии «Мастер»", 150),
        new AchievementDefinition("first-exam", "Пробник пройден", "Заверши первый полноценный пробник", 80),
        new AchievementDefinition("eighty-plus", "Цель 80+", "Получи 80 или больше тестовых баллов в пробнике", 250),
        new AchievementDefinition("error-explorer", "Работа над ошибками", "Исправь пять записей в книге ошибок", 80)
    };

    public static AchievementDefinition Get(string code) =>
        All.FirstOrDefault(item => item.Code == code) ?? throw new KeyNotFoundException(code);
}
