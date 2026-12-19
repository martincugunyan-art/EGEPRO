using MathNet.Numerics.Statistics;

namespace EgeUltra.Mathematics.Statistics;

public sealed record DatasetSummary(int Count, double Mean, double StandardDeviation, double Minimum, double Maximum, double Median);

public sealed class StatisticsCalculator
{
    public DatasetSummary Summarize(IEnumerable<double> values)
    {
        var data = values.Where(double.IsFinite).ToArray();
        if (data.Length == 0) throw new ArgumentException("At least one finite value is required.", nameof(values));
        var sorted = data.OrderBy(value => value).ToArray();
        var middle = sorted.Length / 2;
        var median = sorted.Length % 2 == 0 ? (sorted[middle - 1] + sorted[middle]) / 2 : sorted[middle];
        return new DatasetSummary(
            data.Length,
            data.Mean(),
            data.Length > 1 ? data.StandardDeviation() : 0,
            sorted[0],
            sorted[^1],
            median);
    }

    public double LinearRegressionSlope(IEnumerable<double> xValues, IEnumerable<double> yValues)
    {
        var xs = xValues.ToArray();
        var ys = yValues.ToArray();
        if (xs.Length != ys.Length || xs.Length < 2) throw new ArgumentException("Equal datasets with at least two points are required.");
        var meanX = xs.Mean();
        var meanY = ys.Mean();
        var denominator = xs.Sum(x => (x - meanX) * (x - meanX));
        if (Math.Abs(denominator) < 1e-12) throw new InvalidOperationException("Regression is undefined when all X values are equal.");
        return xs.Zip(ys).Sum(pair => (pair.First - meanX) * (pair.Second - meanY)) / denominator;
    }
}
