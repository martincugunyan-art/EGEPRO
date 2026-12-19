using System.Text.RegularExpressions;

namespace EgeUltra.Russian.Syntax;

public sealed record SyntaxToken(string Text, string PartOfSpeech, string Role);
public sealed record SyntaxLink(string From, string To, string Relation);
public sealed record SentenceDiagram(IReadOnlyList<SyntaxToken> Tokens, IReadOnlyList<SyntaxLink> Links, string GrammaticalBasis, string Disclaimer);

public sealed class SyntaxAnalyzer
{
    private static readonly Dictionary<string, string> PartsOfSpeech = new(StringComparer.OrdinalIgnoreCase)
    {
        ["я"] = "местоимение", ["ты"] = "местоимение", ["он"] = "местоимение", ["она"] = "местоимение", ["мы"] = "местоимение", ["они"] = "местоимение",
        ["и"] = "союз", ["а"] = "союз", ["но"] = "союз", ["или"] = "союз", ["что"] = "союз/местоимение", ["если"] = "союз", ["потому"] = "союз",
        ["в"] = "предлог", ["во"] = "предлог", ["на"] = "предлог", ["с"] = "предлог", ["со"] = "предлог", ["к"] = "предлог", ["по"] = "предлог", ["за"] = "предлог", ["из"] = "предлог", ["у"] = "предлог", ["о"] = "предлог", ["об"] = "предлог",
        ["не"] = "частица", ["бы"] = "частица", ["же"] = "частица", ["ли"] = "частица",
        ["читать"] = "глагол", ["читает"] = "глагол", ["прочитал"] = "глагол", ["светит"] = "глагол", ["поёт"] = "глагол", ["поет"] = "глагол", ["знаю"] = "глагол", ["придёт"] = "глагол", ["придет"] = "глагол", ["работает"] = "глагол", ["учится"] = "глагол", ["решает"] = "глагол", ["пишет"] = "глагол",
        ["быстро"] = "наречие", ["ярко"] = "наречие", ["очень"] = "наречие", ["вчера"] = "наречие", ["сегодня"] = "наречие", ["здесь"] = "наречие",
        [" интересная"] = "прилагательное", ["интересная"] = "прилагательное", ["красивый"] = "прилагательное", ["новый"] = "прилагательное", ["сложный"] = "прилагательное", ["хороший"] = "прилагательное"
    };

    public SentenceDiagram Analyze(string? sentence)
    {
        var text = (sentence ?? string.Empty).Trim();
        var words = Regex.Matches(text, @"[\p{L}\p{N}]+(?:[-]\p{L}+)?|[,.;:!?]", RegexOptions.CultureInvariant).Cast<Match>().Select(match => match.Value).ToArray();
        var tokens = words.Select((word, index) => new SyntaxToken(word, GetPartOfSpeech(word), GetRole(word, index, words))).ToArray();
        var links = BuildLinks(tokens);
        var basisWords = tokens.Where(token => token.Role.StartsWith("подлежащее", StringComparison.Ordinal) || token.Role.StartsWith("сказуемое", StringComparison.Ordinal)).Select(token => token.Text).ToArray();
        var basis = basisWords.Length == 0 ? "Не определена эвристически" : string.Join(" ", basisWords);
        return new SentenceDiagram(tokens, links, basis,
            "Учебный эвристический разбор для тренировки, не полный синтаксический парсер. Проверяй спорные случаи по грамматике и контексту.");
    }

    private static string GetPartOfSpeech(string word)
    {
        if (PartsOfSpeech.TryGetValue(word, out var known)) return known;
        if (Regex.IsMatch(word, @"^[,.;:!?]$")) return "знак препинания";
        if (Regex.IsMatch(word, @"(еть|ать|ять|уть|ыть|ит|ет|ут|ют|ал|ял|ила|ыла|ло$)", RegexOptions.IgnoreCase)) return "глагол (эвристика)";
        if (Regex.IsMatch(word, @"(ый|ий|ой|ая|яя|ое|ее|ые|ие)$", RegexOptions.IgnoreCase)) return "прилагательное (эвристика)";
        if (Regex.IsMatch(word, @"(о|е)$", RegexOptions.IgnoreCase)) return "наречие/имя (эвристика)";
        return "имя существительное/другая форма (эвристика)";
    }

    private static string GetRole(string word, int index, IReadOnlyList<string> words)
    {
        var part = GetPartOfSpeech(word);
        if (part.StartsWith("глагол", StringComparison.Ordinal)) return "сказуемое (кандидат)";
        if (part.StartsWith("имя существительное", StringComparison.Ordinal) && index == 0) return "подлежащее (кандидат)";
        if (part.StartsWith("наречие/имя", StringComparison.Ordinal) && index == 0 && word.Length > 0 && char.IsUpper(word[0])) return "подлежащее (кандидат)";
        if (part == "местоимение" && index == 0) return "подлежащее (кандидат)";
        if (part.StartsWith("прилагательное", StringComparison.Ordinal)) return "определение (кандидат)";
        if (part == "наречие" || part.StartsWith("наречие/", StringComparison.Ordinal)) return "обстоятельство (кандидат)";
        if (part == "предлог") return "предлог";
        if (part == "союз" || part.StartsWith("союз/", StringComparison.Ordinal)) return "союз";
        return "член предложения (уточни в контексте)";
    }

    private static IReadOnlyList<SyntaxLink> BuildLinks(IReadOnlyList<SyntaxToken> tokens)
    {
        var links = new List<SyntaxLink>();
        var verb = tokens.FirstOrDefault(token => token.Role.StartsWith("сказуемое", StringComparison.Ordinal));
        var subject = tokens.FirstOrDefault(token => token.Role.StartsWith("подлежащее", StringComparison.Ordinal));
        if (verb is not null && subject is not null) links.Add(new SyntaxLink(subject.Text, verb.Text, "грамматическая основа"));
        for (var index = 0; index < tokens.Count - 1; index++)
        {
            if (tokens[index].PartOfSpeech == "предлог" && index + 1 < tokens.Count)
                links.Add(new SyntaxLink(tokens[index + 1].Text, tokens[index].Text, "предложная связь"));
            if (tokens[index].Role.StartsWith("определение", StringComparison.Ordinal))
                links.Add(new SyntaxLink(tokens[index + 1].Text, tokens[index].Text, "согласование (кандидат)"));
        }
        return links;
    }
}
