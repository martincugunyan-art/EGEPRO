using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.SkiaSharpView;

namespace EgeUltra.Visualization.Graphs;

public sealed class GraphViewModel
{
    public IEnumerable<ISeries> Series { get; private set; } = Array.Empty<ISeries>();
    public IEnumerable<Axis> XAxes { get; private set; } = new[] { new Axis { Name = "X" } };
    public IEnumerable<Axis> YAxes { get; private set; } = new[] { new Axis { Name = "Y" } };

    public void SetPoints(IEnumerable<(double X, double Y)> points, string title = "График", bool connect = true)
    {
        var values = points.Select(point => new ObservablePoint(point.X, point.Y)).ToArray();
        Series = new ISeries[]
        {
            new LineSeries<ObservablePoint>
            {
                Name = title,
                Values = values,
                Fill = null,
                GeometrySize = 5,
                LineSmoothness = connect ? 0.35 : 0
            }
        };
        XAxes = new[] { new Axis { Name = "X", Labeler = value => value.ToString("0.##") } };
        YAxes = new[] { new Axis { Name = "Y", Labeler = value => value.ToString("0.##") } };
    }

    public void SetScoreHistory(IEnumerable<(DateTime Date, int Score)> values)
    {
        var ordered = values.OrderBy(value => value.Date).ToArray();
        Series = new ISeries[]
        {
            new LineSeries<ObservablePoint>
            {
                Name = "Тестовый балл",
                Values = ordered.Select((value, index) => new ObservablePoint(index, value.Score)).ToArray(),
                Fill = null,
                GeometrySize = 8,
                LineSmoothness = 0
            }
        };
        XAxes = new[] { new Axis { Name = "Пробник", Labels = ordered.Select(value => value.Date.ToString("dd.MM")).ToArray() } };
        YAxes = new[] { new Axis { Name = "Баллы", MinLimit = 0, MaxLimit = 100 } };
    }
}
