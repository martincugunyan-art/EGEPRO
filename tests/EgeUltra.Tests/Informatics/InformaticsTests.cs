using EgeUltra.Informatics.Algorithms;
using EgeUltra.Informatics.Python;
using Xunit;

namespace EgeUltra.Tests.Informatics;

public sealed class InformaticsTests
{
    [Fact]
    public void NumberSystemRoundTripsAndRejectsInvalidDigits()
    {
        var converter = new NumberSystemConverter();
        Assert.Equal("101111", converter.Convert("47", 10, 2));
        Assert.Equal("47", converter.Convert("101111", 2, 10));
        Assert.Equal("FF", converter.Convert(255, 16));
        Assert.Throws<FormatException>(() => converter.Parse("102", 2));
    }

    [Fact]
    public void TruthTableCoversAllRows()
    {
        var generator = new TruthTableGenerator();
        var rows = generator.Generate("A and not B");
        Assert.Equal(4, rows.Count);
        Assert.Single(rows.Where(row => row.Result));
        Assert.True(generator.Evaluate("A -> B", new Dictionary<string, bool> { ["A"] = false, ["B"] = false }));
        Assert.False(generator.Evaluate("A -> B", new Dictionary<string, bool> { ["A"] = true, ["B"] = false }));
    }

    [Fact]
    public void GraphAlgorithmsFindPathsAndWeightedRoute()
    {
        var algorithms = new GraphAlgorithms();
        var edges = new[] { new GraphEdge("A", "B"), new GraphEdge("B", "C"), new GraphEdge("A", "D"), new GraphEdge("D", "C", 10) };
        var bfs = algorithms.BreadthFirstSearch(edges, "A", "C");
        Assert.True(bfs.Found);
        Assert.Equal(new[] { "A", "B", "C" }, bfs.Vertices);
        var weighted = algorithms.Dijkstra(new[] { new GraphEdge("A", "B", 1), new GraphEdge("B", "C", 1), new GraphEdge("A", "C", 5) }, "A", "C");
        Assert.Equal(2, weighted.TotalWeight);
        Assert.Equal(new[] { "A", "B", "C" }, weighted.Vertices);
    }

    [Fact]
    public void VisualizerProducesRealSortingAndSearchSteps()
    {
        var visualizer = new AlgorithmVisualizer();
        var sort = visualizer.BubbleSort(new[] { 3, 1, 2 });
        Assert.Equal(new[] { 1, 2, 3 }, sort[^1].Values);
        var search = visualizer.BinarySearch(new[] { 1, 3, 5, 7 }, 5);
        Assert.Equal("Найдено", search[^1].Operation);
        Assert.Contains(visualizer.FactorialTrace(4), line => line.Contains("базовый"));
    }

    [Fact]
    public async Task PythonPolicyRejectsDangerousCodeBeforeProcessStart()
    {
        var runner = new PythonCodeRunner();
        var result = await runner.RunAsync("import os\nprint(os.getcwd())");
        Assert.True(result.RejectedByPolicy);
        Assert.False(result.Success);
        var safe = new PythonSafetyAnalyzer().Analyze("print(2 + 2)");
        Assert.True(safe.IsAllowed);
    }
}
