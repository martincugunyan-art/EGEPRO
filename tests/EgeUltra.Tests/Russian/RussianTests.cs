using EgeUltra.Russian.Essays;
using EgeUltra.Russian.Syntax;
using Xunit;

namespace EgeUltra.Tests.Russian;

public sealed class RussianTests
{
    [Fact]
    public void EssayAnalyzerCountsTextAndGivesNonExpertFeedback()
    {
        var service = new EssayAnalysisService();
        var analysis = service.Analyze("Проблема чтения важна. Автор считает, что чтение развивает мышление. Например, регулярная практика помогает. Таким образом, вывод очевиден. ложить");
        Assert.True(analysis.WordCount > 10);
        Assert.True(analysis.SentenceCount >= 4);
        Assert.Contains(analysis.SpellingFindings, finding => finding.Fragment.Equals("ложить", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("не заменяет", analysis.Disclaimer);
        Assert.True(analysis.Structure.Count >= 5);
    }

    [Fact]
    public void SyntaxAnalyzerBuildsDiagramWithDisclaimer()
    {
        var diagram = new SyntaxAnalyzer().Analyze("Солнце светит ярко");
        Assert.Equal(3, diagram.Tokens.Count);
        Assert.Contains("Солнце", diagram.GrammaticalBasis);
        Assert.Contains("эвристический", diagram.Disclaimer);
    }
}
