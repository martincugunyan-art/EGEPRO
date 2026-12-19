using EgeUltra.Mathematics.Geometry;
using EgeUltra.Mathematics.Graphing;
using EgeUltra.Mathematics.Statistics;
using Xunit;

namespace EgeUltra.Tests.Mathematics;

public sealed class MathematicsTests
{
    [Fact]
    public void ExpressionEvaluatesAndGraphCalculatesDerivativeAndTangent()
    {
        var parser = new ExpressionParser();
        var expression = parser.Parse("x^2 + 2*x + 1");
        Assert.Equal(16, expression.Evaluate(3), 8);
        var calculator = new FunctionGraphCalculator();
        Assert.Equal(8, calculator.Derivative("x^2+2*x+1", 3), 4);
        var tangent = calculator.Tangent("x^2+2*x+1", 3);
        Assert.Equal(8, tangent.Slope, 4);
        Assert.Equal(16, tangent.Evaluate(3), 4);
        Assert.Equal(241, calculator.BuildPoints("x^2", -2, 2).Count);
    }

    [Fact]
    public void GraphFindsMinimumAndIntersections()
    {
        var calculator = new FunctionGraphCalculator();
        var extrema = calculator.FindExtrema("x^2", -3, 3);
        Assert.Contains(extrema, item => item.Kind.Contains("минимум", StringComparison.OrdinalIgnoreCase) && Math.Abs(item.X) < 0.01);
        var intersections = calculator.FindIntersections("x^2", "2*x+1", -5, 5);
        Assert.Equal(2, intersections.Count);
    }

    [Fact]
    public void GeometryUsesRealFormulas()
    {
        var calculator = new SolidGeometryCalculator();
        Assert.Equal(27, calculator.Measure(SolidKind.Cube, 3).Volume, 8);
        Assert.Equal(20 * Math.PI, calculator.Measure(SolidKind.Cylinder, 2, h: 5).Volume, 8);
        Assert.Equal(4 * Math.PI * 8 / 3, calculator.Measure(SolidKind.Sphere, 2).Volume, 8);
        Assert.Throws<ArgumentOutOfRangeException>(() => calculator.Measure(SolidKind.Cube, -1));
    }

    [Fact]
    public void StatisticsUsesMathNetAndRegression()
    {
        var calculator = new StatisticsCalculator();
        var summary = calculator.Summarize(new[] { 1.0, 2.0, 3.0, 4.0 });
        Assert.Equal(2.5, summary.Mean, 8);
        Assert.Equal(2.5, summary.Median, 8);
        Assert.Equal(2, calculator.LinearRegressionSlope(new[] { 1.0, 2.0, 3.0 }, new[] { 3.0, 5.0, 7.0 }), 8);
    }
}
