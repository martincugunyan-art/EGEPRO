using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace EgeUltra.App.Controls;

/// <summary>
/// Lightweight premium analytics surface. Every number comes from the owning ViewModel;
/// the control never creates sample data. Bars are calmed, lines are smoothed and the
/// plot always keeps a white background with a hairline grid and readable labels.
/// </summary>
public sealed partial class AnalyticsChart : UserControl
{
    private readonly List<BarValue> _bars = new();
    private readonly List<LineValue> _lines = new();
    private ChartMode _mode;
    private bool _hasData;

    public AnalyticsChart()
    {
        InitializeComponent();
        Loaded += (_, _) => Render();
        SizeChanged += (_, _) => Render();
    }

    /// <summary>Subject mastery bars. <paramref name="hasData"/> is false when the profile has no persisted attempts.</summary>
    public void SetSubjectMastery(IEnumerable<(string Label, double Value)> values, bool hasData)
    {
        _mode = ChartMode.Bars;
        _bars.Clear();
        _bars.AddRange(values.Select(value => new BarValue(value.Label, Math.Clamp(value.Value, 0, 1))));
        _lines.Clear();
        _hasData = hasData && _bars.Count > 0;
        Render();
    }

    public void SetAttemptTrend(IEnumerable<(string Label, double Attempts, double Correct)> values)
    {
        _mode = ChartMode.Lines;
        _lines.Clear();
        _lines.AddRange(values.Select(value => new LineValue(value.Label, Math.Max(0, value.Attempts), Math.Max(0, value.Correct))));
        _bars.Clear();
        _hasData = _lines.Any(value => value.Attempts > 0);
        Render();
    }

    private void Render()
    {
        Plot.Children.Clear();
        EmptyHost.Visibility = Visibility.Collapsed;
        if (ActualWidth < 120 || ActualHeight < 100) return;

        if (_mode == ChartMode.Bars) RenderBars();
        else RenderLines();
    }

    private void RenderBars()
    {
        const double left = 42;
        const double right = 12;
        const double top = 34;
        const double bottom = 38;
        var plotWidth = Math.Max(1, ActualWidth - left - right);
        var plotHeight = Math.Max(1, ActualHeight - top - bottom);
        DrawGrid(left, top, plotWidth, plotHeight, 1, value => value.ToString("P0"));
        if (!_hasData || _bars.Count == 0)
        {
            ShowEmpty();
            return;
        }

        var slot = plotWidth / _bars.Count;
        for (var index = 0; index < _bars.Count; index++)
        {
            var bar = _bars[index];
            var barWidth = Math.Min(64, slot * 0.26);
            var x = left + slot * index + (slot - barWidth) / 2;
            var barHeight = Math.Clamp(bar.Value, 0, 1) * plotHeight;
            var y = top + plotHeight - barHeight;

            var track = new Border
            {
                Width = barWidth,
                Height = plotHeight,
                CornerRadius = new CornerRadius(10),
                Background = ResourceBrush("ChartTrackBrush", Brushes.WhiteSmoke)
            };
            Canvas.SetLeft(track, x);
            Canvas.SetTop(track, top);
            Plot.Children.Add(track);

            if (barHeight > 1)
            {
                var fill = new Border
                {
                    Width = barWidth,
                    Height = barHeight,
                    CornerRadius = new CornerRadius(10),
                    Background = SeriesBrush(index)
                };
                Canvas.SetLeft(fill, x);
                Canvas.SetTop(fill, y);
                Plot.Children.Add(fill);
            }

            var valueLabel = MakeText(bar.Value.ToString("P0"), slot, 22, 15, FontWeights.SemiBold, "TextPrimary");
            Canvas.SetLeft(valueLabel, left + slot * index);
            Canvas.SetTop(valueLabel, Math.Max(0, y - 26));
            Plot.Children.Add(valueLabel);

            var label = MakeText(bar.Label, slot - 6, 20, 12.5, FontWeights.Normal, "TextSecondary");
            label.TextTrimming = TextTrimming.CharacterEllipsis;
            Canvas.SetLeft(label, left + slot * index + 3);
            Canvas.SetTop(label, top + plotHeight + 12);
            Plot.Children.Add(label);
        }
    }

    private void RenderLines()
    {
        const double left = 34;
        const double right = 14;
        const double top = 18;
        const double bottom = 38;
        var plotWidth = Math.Max(1, ActualWidth - left - right);
        var plotHeight = Math.Max(1, ActualHeight - top - bottom);
        var maximum = NiceMaximum(_lines.SelectMany(value => new[] { value.Attempts, value.Correct }).DefaultIfEmpty(0).Max());
        DrawGrid(left, top, plotWidth, plotHeight, maximum, value => value.ToString("0", System.Globalization.CultureInfo.InvariantCulture));
        if (!_hasData || _lines.Count == 0)
        {
            ShowEmpty();
            return;
        }

        var slot = _lines.Count > 1 ? plotWidth / (_lines.Count - 1) : plotWidth;
        for (var index = 0; index < _lines.Count; index++)
        {
            var label = MakeText(_lines[index].Label, Math.Max(40, slot), 18, 12, FontWeights.Normal, "TextSecondary");
            Canvas.SetLeft(label, left + slot * index - Math.Max(40, slot) / 2);
            Canvas.SetTop(label, top + plotHeight + 12);
            Plot.Children.Add(label);
        }

        var attemptPoints = BuildPoints(left, top, plotWidth, plotHeight, maximum, value => value.Attempts, slot);
        var correctPoints = BuildPoints(left, top, plotWidth, plotHeight, maximum, value => value.Correct, slot);
        DrawArea(attemptPoints, top + plotHeight, ResourceColor("ChartGreenBrush", Color.FromRgb(0x78, 0xB8, 0x5F)));
        DrawCurve(attemptPoints, ResourceBrush("ChartGreenBrush", Brushes.Green));
        DrawCurve(correctPoints, ResourceBrush("ChartBlueBrush", Brushes.SteelBlue));
        DrawMarkers(attemptPoints, ResourceBrush("ChartGreenBrush", Brushes.Green));
        DrawMarkers(correctPoints, ResourceBrush("ChartBlueBrush", Brushes.SteelBlue));
    }

    private List<Point> BuildPoints(double left, double top, double width, double height, double maximum,
        Func<LineValue, double> selector, double slot)
    {
        var points = new List<Point>(_lines.Count);
        for (var index = 0; index < _lines.Count; index++)
        {
            var x = left + slot * index;
            var value = Math.Clamp(selector(_lines[index]) / maximum, 0, 1);
            points.Add(new Point(x, top + height - value * height));
        }
        return points;
    }

    private void DrawGrid(double left, double top, double width, double height, double maximum, Func<double, string> format)
    {
        const int steps = 4;
        var gridBrush = ResourceBrush("ChartGridBrush", Brushes.Gainsboro);
        for (var index = 0; index <= steps; index++)
        {
            var y = top + height * index / steps;
            var line = new Line
            {
                X1 = left,
                X2 = left + width,
                Y1 = y,
                Y2 = y,
                Stroke = gridBrush,
                StrokeThickness = 1,
                SnapsToDevicePixels = true
            };
            Plot.Children.Add(line);
            var value = maximum * (steps - index) / steps;
            var label = MakeText(format(value), 40, 16, 11, FontWeights.Normal, "TextSecondary");
            label.TextAlignment = TextAlignment.Right;
            label.HorizontalAlignment = HorizontalAlignment.Right;
            Canvas.SetLeft(label, 0);
            Canvas.SetTop(label, Math.Max(0, y - 8));
            Plot.Children.Add(label);
        }
    }

    private void DrawArea(IReadOnlyList<Point> points, double baseline, Color color)
    {
        if (points.Count < 2) return;
        var geometry = BuildSmoothGeometry(points, baseline);
        var brush = new LinearGradientBrush(
            Color.FromArgb(56, color.R, color.G, color.B),
            Color.FromArgb(0, color.R, color.G, color.B),
            new Point(0, 0), new Point(0, 1));
        brush.Freeze();
        Plot.Children.Add(new System.Windows.Shapes.Path { Data = geometry, Fill = brush });
    }

    private void DrawCurve(IReadOnlyList<Point> points, Brush brush)
    {
        if (points.Count < 2) return;
        Plot.Children.Add(new System.Windows.Shapes.Path
        {
            Data = BuildSmoothGeometry(points, null),
            Stroke = brush,
            StrokeThickness = 2.4,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            Fill = Brushes.Transparent
        });
    }

    private void DrawMarkers(IReadOnlyList<Point> points, Brush brush)
    {
        foreach (var point in points)
        {
            var marker = new Ellipse
            {
                Width = 8,
                Height = 8,
                Fill = ResourceBrush("CardBackground", Brushes.White),
                Stroke = brush,
                StrokeThickness = 2
            };
            Canvas.SetLeft(marker, point.X - 4);
            Canvas.SetTop(marker, point.Y - 4);
            Plot.Children.Add(marker);
        }
    }

    /// <summary>Catmull-Rom control points converted into a smooth cubic Bezier series.</summary>
    private static PathGeometry BuildSmoothGeometry(IReadOnlyList<Point> points, double? closeAtY)
    {
        var geometry = new PathGeometry();
        var figure = new PathFigure
        {
            StartPoint = closeAtY is { } baseline ? new Point(points[0].X, baseline) : points[0],
            IsClosed = closeAtY is not null,
            IsFilled = closeAtY is not null
        };
        if (closeAtY.HasValue) figure.Segments.Add(new LineSegment(points[0], true));
        var minY = points.Min(point => point.Y);
        var maxY = points.Max(point => point.Y);
        for (var index = 0; index < points.Count - 1; index++)
        {
            var previous = index == 0 ? points[0] : points[index - 1];
            var current = points[index];
            var next = points[index + 1];
            var after = index + 2 < points.Count ? points[index + 2] : next;
            var control1 = new Point(
                current.X + (next.X - previous.X) / 6.0,
                Math.Clamp(current.Y + (next.Y - previous.Y) / 6.0, minY - 6, maxY + 6));
            var control2 = new Point(
                next.X - (after.X - current.X) / 6.0,
                Math.Clamp(next.Y - (after.Y - current.Y) / 6.0, minY - 6, maxY + 6));
            figure.Segments.Add(new BezierSegment(control1, control2, next, true));
        }
        if (closeAtY is { } endY)
        {
            figure.Segments.Add(new LineSegment(new Point(points[^1].X, endY), true));
        }
        geometry.Figures.Add(figure);
        geometry.Freeze();
        return geometry;
    }

    private void ShowEmpty()
    {
        EmptyHost.Visibility = Visibility.Visible;
        EmptyText.Text = "Пока недостаточно данных. Пройди первые тренировочные задания, чтобы увидеть статистику";
    }

    private static double NiceMaximum(double value)
    {
        if (value <= 4) return 4;
        var step = Math.Max(1, Math.Ceiling(value / 4));
        return step * 4;
    }

    private TextBlock MakeText(string text, double width, double height, double fontSize, FontWeight weight, string foregroundKey) => new()
    {
        Text = text,
        Width = Math.Max(1, width),
        Height = height,
        FontSize = fontSize,
        FontWeight = weight,
        FontFamily = TryFindResource("PremiumFontFamily") as FontFamily ?? new FontFamily("Segoe UI"),
        Foreground = ResourceBrush(foregroundKey, Brushes.Gray),
        TextAlignment = TextAlignment.Center,
        TextWrapping = TextWrapping.NoWrap,
        VerticalAlignment = VerticalAlignment.Top,
        IsHitTestVisible = false
    };

    private Brush SeriesBrush(int index) => index switch
    {
        0 => ResourceBrush("ChartGreenBrush", Brushes.Green),
        1 => ResourceBrush("MathBrush", Brushes.SteelBlue),
        _ => ResourceBrush("InformaticsBrush", Brushes.Teal)
    };

    private Brush ResourceBrush(string key, Brush fallback) =>
        TryFindResource(key) as Brush ?? Application.Current?.TryFindResource(key) as Brush ?? fallback;

    private Color ResourceColor(string key, Color fallback)
    {
        var brush = ResourceBrush(key, Brushes.Transparent) as SolidColorBrush;
        return brush?.Color ?? fallback;
    }

    private enum ChartMode { Bars, Lines }
    private sealed record BarValue(string Label, double Value);
    private sealed record LineValue(string Label, double Attempts, double Correct);
}
