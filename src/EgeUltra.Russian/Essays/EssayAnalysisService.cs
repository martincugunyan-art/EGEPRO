using System.Text.RegularExpressions;

namespace EgeUltra.Russian.Essays;

public sealed record TextFinding(string Kind, string Fragment, string Recommendation, int? Position = null);
public sealed record EssayStructureSegment(string Name, bool Detected, string Evidence, string Recommendation);
public sealed record EssayAnalysis(
    int WordCount,
    int SentenceCount,
    int ParagraphCount,
    int LongSentenceCount,
    IReadOnlyList<string> RepeatedWords,
    IReadOnlyList<TextFinding> SpellingFindings,
    IReadOnlyList<TextFinding> PunctuationFindings,
    IReadOnlyList<EssayStructureSegment> Structure,
    IReadOnlyList<string> LogicRecommendations,
    IReadOnlyList<string> CriteriaHints,
    string Disclaimer);

public sealed partial class EssayAnalysisService
{
    private static readonly HashSet<string> StopWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "и", "в", "во", "не", "на", "с", "со", "как", "что", "это", "он", "она", "они", "мы", "я", "то", "за", "из", "у", "о", "об", "но", "а", "или", "если", "к", "по", "для", "от", "до", "при", "так", "же", "бы", "его", "ее", "её", "their"
    };

    private static readonly IReadOnlyDictionary<string, string> CommonMisspellings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["ложить"] = "Используй «класть»; «ложить» в нормативном литературном языке не используется.",
        ["ехай"] = "Нормативная форма повелительного наклонения — «поезжай».",
        ["ихний"] = "Используй притяжательное местоимение «их».",
        ["втечение"] = "Предлог с существительным пишется раздельно: «в течение».",
        ["вследствие"] = "Проверь конструкцию: «вследствие» — предлог в «вследствие чего-то», не путай с «в следствии»."
    };

    public EssayAnalysis Analyze(string? text)
    {
        var value = text ?? string.Empty;
        var words = Words(value);
        var sentences = Sentences(value);
        var paragraphs = value.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
            .Select(paragraph => paragraph.Trim()).Where(paragraph => paragraph.Length > 0).ToArray();
        var repeated = words.Where(word => !StopWords.Contains(word) && word.Length > 3)
            .GroupBy(word => word, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() >= 3)
            .OrderByDescending(group => group.Count()).Take(8).Select(group => $"{group.Key} ({group.Count()})").ToArray();
        var spelling = FindSpelling(value, words);
        var punctuation = FindPunctuation(value);
        var structure = AnalyzeStructure(value);
        var logic = AnalyzeLogic(sentences, paragraphs, words);
        return new EssayAnalysis(
            words.Count,
            sentences.Count,
            paragraphs.Length,
            sentences.Count(sentence => Words(sentence).Count > 35),
            repeated,
            spelling,
            punctuation,
            structure,
            logic,
            CriteriaHints(),
            "Локальный эвристический разбор помогает редактировать текст, но не выставляет гарантированную оценку эксперта и не заменяет актуальные критерии ФИПИ.");
    }

    private static List<TextFinding> FindSpelling(string text, IReadOnlyList<string> words)
    {
        var findings = new List<TextFinding>();
        foreach (var pair in CommonMisspellings)
        {
            var match = Regex.Match(text, $@"(?<!\p{{L}}){Regex.Escape(pair.Key)}(?!\p{{L}})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (match.Success) findings.Add(new TextFinding("Орфография", match.Value, pair.Value, match.Index));
        }
        foreach (var match in Regex.Matches(text, @"\b(\p{L})\1\1+\p{L}*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant).Cast<Match>())
            findings.Add(new TextFinding("Возможная опечатка", match.Value, "Проверь повтор букв по словарю; эвристика может ошибаться.", match.Index));
        return findings.Take(30).ToList();
    }

    private static List<TextFinding> FindPunctuation(string text)
    {
        var findings = new List<TextFinding>();
        foreach (var match in Regex.Matches(text, @"\s+[,.;:!?]", RegexOptions.CultureInvariant).Cast<Match>())
            findings.Add(new TextFinding("Пунктуация", match.Value, "Убери пробел перед знаком препинания.", match.Index));
        foreach (var match in Regex.Matches(text, @"[,.;:!?](?=\p{L})", RegexOptions.CultureInvariant).Cast<Match>())
            findings.Add(new TextFinding("Пунктуация", match.Value, "После знака обычно нужен пробел; проверь исключение для сокращений и чисел.", match.Index));
        foreach (var match in Regex.Matches(text, @"[!?\.]{2,}", RegexOptions.CultureInvariant).Cast<Match>())
            findings.Add(new TextFinding("Пунктуация", match.Value, "Проверь повтор знаков; многоточие оформляется тремя точками.", match.Index));
        if (text.Count(character => character == '"') % 2 != 0)
            findings.Add(new TextFinding("Кавычки", "\"", "Проверь парность кавычек."));
        if (text.Count(character => character == '(') != text.Count(character => character == ')'))
            findings.Add(new TextFinding("Скобки", "()", "Проверь парность круглых скобок."));
        return findings.Take(40).ToList();
    }

    private static IReadOnlyList<EssayStructureSegment> AnalyzeStructure(string text)
    {
        return new[]
        {
            Segment("Проблема", new[] { "проблем", "вопрос", "актуальн", "рассмотрим" }, "Сформулируй проблемный вопрос, а не только тему."),
            Segment("Позиция", new[] { "позици", "счита", "убежд", "я думаю", "автор считает" }, "Отдели позицию автора от собственной и сформулируй тезис."),
            Segment("Комментарий", new[] { "автор", "текст", "показывает", "рассуждает", "пример" }, "Покажи, как раскрыта проблема в исходном тексте."),
            Segment("Аргументы", new[] { "аргумент", "например", "так как", "потому что", "доказательств" }, "Добавь тезис, причину и релевантный пример."),
            Segment("Вывод", new[] { "вывод", "итак", "следовательно", "таким образом", "в заключение" }, "Заверши выводом, который следует из рассуждения.")
        };

        EssayStructureSegment Segment(string name, string[] markers, string recommendation)
        {
            var evidence = markers.FirstOrDefault(marker => text.Contains(marker, StringComparison.OrdinalIgnoreCase)) ?? string.Empty;
            return new EssayStructureSegment(name, evidence.Length > 0, evidence, recommendation);
        }
    }

    private static IReadOnlyList<string> AnalyzeLogic(IReadOnlyList<string> sentences, IReadOnlyList<string> paragraphs, IReadOnlyList<string> words)
    {
        var recommendations = new List<string>();
        if (sentences.Count == 0 && words.Count > 0) recommendations.Add("Добавь завершающие знаки, чтобы предложения были различимы.");
        if (sentences.Any(sentence => Words(sentence).Count > 35)) recommendations.Add("Разбей слишком длинные предложения: в каждом оставь одну главную мысль.");
        if (paragraphs.Length == 1 && words.Count > 80) recommendations.Add("Раздели текст на смысловые абзацы: проблема, комментарий, аргументы, вывод.");
        var starts = sentences.Select(sentence => Words(sentence).FirstOrDefault() ?? string.Empty).Where(word => word.Length > 0).ToArray();
        if (starts.GroupBy(word => word, StringComparer.OrdinalIgnoreCase).Any(group => group.Count() > 2))
            recommendations.Add("Разнообразь начала предложений и проверь логические связки между абзацами.");
        if (recommendations.Count == 0) recommendations.Add("Структура читается локально; теперь сверь содержание с заданием и критериями эксперта.");
        return recommendations;
    }

    private static IReadOnlyList<string> CriteriaHints() => new[]
    {
        "Проверь формулировку проблемы и комментарий по исходному тексту.",
        "Проверь позицию автора и собственную позицию отдельно.",
        "Для каждого аргумента проверь тезис → объяснение → пример → мини-вывод.",
        "Проверь композицию, абзацы, логические связки и оформление.",
        "Орфография, пунктуация и грамматика проверяются отдельно; автоматический счёт не является экспертной оценкой.",
        "Сверь задание и критерии с официальными материалами выбранного года или импортируй их у пользователя."
    };

    private static List<string> Words(string text) => Regex.Matches(text, @"\p{L}+(?:[-’']\p{L}+)?", RegexOptions.CultureInvariant).Cast<Match>().Select(match => match.Value).ToList();
    private static List<string> Sentences(string text) => Regex.Split(text.Trim(), @"(?<=[.!?])\s+").Where(sentence => !string.IsNullOrWhiteSpace(sentence)).ToList();
}
