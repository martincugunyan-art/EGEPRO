namespace EgeUltra.Mathematics.Graphing;

public sealed record GraphPoint(double X, double Y);
public sealed record TangentLine(double X, double Slope, double Intercept)
{
    public double Evaluate(double x) => Slope * x + Intercept;
}
public sealed record Extremum(double X, double Y, string Kind);

public sealed class FunctionGraphCalculator
{
    private readonly ExpressionParser _parser = new();

    public IReadOnlyList<GraphPoint> BuildPoints(string expression, double minX, double maxX, int count = 241)
    {
        if (maxX <= minX) throw new ArgumentException("maxX must be greater than minX.");
        if (count is < 2 or > 5000) throw new ArgumentOutOfRangeException(nameof(count));
        var function = _parser.Parse(expression);
        var points = new List<GraphPoint>(count);
        for (var index = 0; index < count; index++)
        {
            var x = minX + (maxX - minX) * index / (count - 1);
            var y = function.Evaluate(x);
            if (double.IsFinite(y)) points.Add(new GraphPoint(x, y));
        }
        return points;
    }

    public double Derivative(string expression, double x, double? step = null)
    {
        var function = _parser.Parse(expression);
        var h = step ?? Math.Max(1e-5, Math.Abs(x) * 1e-5);
        // Five-point stencil reduces truncation error while remaining a local, explainable approximation.
        return (function.Evaluate(x - 2 * h) - 8 * function.Evaluate(x - h) + 8 * function.Evaluate(x + h) - function.Evaluate(x + 2 * h)) / (12 * h);
    }

    public TangentLine Tangent(string expression, double x)
    {
        var function = _parser.Parse(expression);
        var y = function.Evaluate(x);
        var slope = Derivative(expression, x);
        if (!double.IsFinite(y) || !double.IsFinite(slope))
            throw new InvalidOperationException("Tangent is undefined at this point.");
        return new TangentLine(x, slope, y - slope * x);
    }

    public IReadOnlyList<Extremum> FindExtrema(string expression, double minX, double maxX, int samples = 500)
    {
        if (samples < 20) throw new ArgumentOutOfRangeException(nameof(samples));
        var function = _parser.Parse(expression);
        var result = new List<Extremum>();
        var step = (maxX - minX) / samples;
        var previousX = minX;
        var previous = Derivative(expression, previousX);
        for (var index = 1; index <= samples; index++)
        {
            var x = minX + index * step;
            var current = Derivative(expression, x);
            var crossesZero = previous < 0 && current >= 0 || previous > 0 && current <= 0;
            if (double.IsFinite(previous) && double.IsFinite(current) && crossesZero)
            {
                var root = BisectDerivative(expression, previousX, x);
                var y = function.Evaluate(root);
                result.Add(new Extremum(root, y, previous > 0 ? "Локальный максимум" : "Локальный минимум"));
            }
            previousX = x;
            previous = current;
        }
        return result;
    }

    public IReadOnlyList<GraphPoint> FindIntersections(string first, string second, double minX, double maxX, int samples = 500)
    {
        var a = _parser.Parse(first);
        var b = _parser.Parse(second);
        var result = new List<GraphPoint>();
        var step = (maxX - minX) / samples;
        var previousX = minX;
        var previous = a.Evaluate(previousX) - b.Evaluate(previousX);
        for (var index = 1; index <= samples; index++)
        {
            var x = minX + index * step;
            var current = a.Evaluate(x) - b.Evaluate(x);
            if (double.IsFinite(previous) && double.IsFinite(current))
            {
                if (Math.Abs(current) < 1e-8) result.Add(new GraphPoint(x, a.Evaluate(x)));
                else if (previous * current < 0)
                {
                    var left = previousX;
                    var right = x;
                    for (var iteration = 0; iteration < 60; iteration++)
                    {
                        var middle = (left + right) / 2;
                        var value = a.Evaluate(middle) - b.Evaluate(middle);
                        if ((a.Evaluate(left) - b.Evaluate(left)) * value <= 0) right = middle;
                        else left = middle;
                    }
                    var root = (left + right) / 2;
                    result.Add(new GraphPoint(root, a.Evaluate(root)));
                }
            }
            previousX = x;
            previous = current;
        }
        return result.GroupBy(point => Math.Round(point.X, 7)).Select(group => group.First()).ToArray();
    }

    private double BisectDerivative(string expression, double left, double right)
    {
        var leftValue = Derivative(expression, left);
        for (var iteration = 0; iteration < 60; iteration++)
        {
            var middle = (left + right) / 2;
            var value = Derivative(expression, middle);
            if (leftValue * value <= 0) right = middle;
            else { left = middle; leftValue = value; }
        }
        return (left + right) / 2;
    }
}
