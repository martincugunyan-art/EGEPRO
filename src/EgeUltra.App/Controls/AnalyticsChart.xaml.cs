using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace EgeUltra.App.Controls;

/// <summary>
/// Lightweight WPF analytics surface. Values are supplied by the owning ViewModel;
/// the control never creates sample data and redraws when its layout changes.
/// </summary>
public sealed partial class AnalyticsChart : UserControl
{
    private readonly List<BarValue> _bars = new();
    private readonly List<LineValue> _lines = new();
    private ChartMode _mode;

    public AnalyticsChart()
    {
        InitializeComponent();
        Loaded += (_, _) => Render();
        SizeChanged += (_, _) => Render();
    }

    public void SetSubjectMastery(IEnumerable<(string Label, double Value, string ColorHex)> values)
    {
        _mode = ChartMode.Bars;
        _bars.Clear();
        _bars.AddRange(values.Select(value => new BarValue(value.Label, Math.Clamp(value.Value, 0, 1), value.ColorHex)));
        _lines.Clear();
        Render();
    }

    public void SetAttemptTrend(IEnumerable<(string Label, double Attempts, double Correct)> values)
    {
        _mode = ChartMode.Lines;
        _lines.Clear();
        _lines.AddRange(values.Select(value => new LineValue(value.Label, Math.Max(0, value.Attempts), Math.Max(0, value.Correct))));
        _bars.Clear();
        Render();
    }

    private void Render()
    {
        Plot.Children.Clear();
        var hasValues = _mode == ChartMode.Bars ? _bars.Count > 0 : _lines.Count > 0;
        EmptyText.Visibility = hasValues ? Visibility.Collapsed : Visibility.Visible;
        if (!hasValues || ActualWidth < 80 || ActualHeight < 80) return;

        const double left = 46;
        const double right = 18;
        const double top = 24;
        const double bottom = 42;
        var plotWidth = Math.Max(1, ActualWidth - left - right);
        var plotHeight = Math.Max(1, ActualHeight - top - bottom);
        var maximum = _mode == ChartMode.Bars
            ? 1
            : Math.Max(1, _lines.SelectMany(value => new[] { value.Attempts, value.Correct }).DefaultIfEmpty(1).Max());
        DrawGrid(left, top, plotWidth, plotHeight, maximum);

        if (_mode == ChartMode.Bars) DrawBars(left, top, plotWidth, plotHeight);
        else DrawLines(left, top, plotWidth, plotHeight, maximum);
    }

    private void DrawGrid(double left, double top, double width, double height, double maximum)
    {
        for (var index = 0; index <= 4; index++)
        {
            var y = top + height * index / 4;
            Plot.Children.Add(new Line
            {
                X1 = left, X2 = left + width, Y1 = y, Y2 = y,
                Stroke = ResourceBrush("BorderBrush", Brushes.LightGray),
                StrokeThickness = 1,
                StrokeDashArray = new DoubleCollection { 4, 5 }
            });
            var value = maximum * (4 - index) / 4;
            var label = MakeText(_mode == ChartMode.Bars ? value.ToString("P0") : value.ToString("0.##"), 38, 16);
            label.TextAlignment = TextAlignment.Right;
            Canvas.SetLeft(label, 0);
            Canvas.SetTop(label, Math.Max(0, y - 8));
            Plot.Children.Add(label);
        }
    }

    private void DrawBars(double left, double top, double width, double height)
    {
        var slot = width / _bars.Count;
        for (var index = 0; index < _bars.Count; index++)
        {
            var value = _bars[index];
            var barWidth = Math.Min(78, slot * 0.56);
            var x = left + slot * index + (slot - barWidth) / 2;
            var barHeight = Math.Clamp(value.Value, 0, 1) * height;
            var y = top + height - barHeight;
            Plot.Children.Add(new Border
            {
                Width = barWidth,
                Height = height,
                CornerRadius = new CornerRadius(13),
                Background = ResourceBrush("InputBackground", Brushes.WhiteSmoke),
                Opacity = 0.72
            }.Also(border => { Canvas.SetLeft(border, x); Canvas.SetTop(border, top); }));
            if (barHeight > 0)
            {
                Plot.Children.Add(new Border
                {
                    Width = barWidth,
                    Height = barHeight,
                    CornerRadius = new CornerRadius(13),
                    Background = BrushFromHex(value.ColorHex)
                }.Also(border => { Canvas.SetLeft(border, x); Canvas.SetTop(border, y); }));
            }
            var valueLabel = MakeText(value.Value.ToString("P0"), slot, 20);
            Canvas.SetLeft(valueLabel, left + slot * index);
            Canvas.SetTop(valueLabel, Math.Max(0, y - 25));
            Plot.Children.Add(valueLabel);
            var label = MakeText(value.Label, slot, 28);
            label.TextTrimming = TextTrimming.CharacterEllipsis;
            Canvas.SetLeft(label, left + slot * index);
            Canvas.SetTop(label, top + height + 12);
            Plot.Children.Add(label);
        }
    }

    private void DrawLines(double left, double top, double width, double height, double maximum)
    {
        var total = _lines.Sum(value => value.Attempts);
        for (var index = 0; index < _lines.Count; index++)
        {
            var label = MakeText(_lines[index].Label, Math.Max(42, width / _lines.Count), 24);
            Canvas.SetLeft(label, left + width * index / Math.Max(1, _lines.Count - 1) - label.Width / 2);
            Canvas.SetTop(label, top + height + 12);
            Plot.Children.Add(label);
        }
        if (total <= 0)
        {
            EmptyText.Text = "Нет сохранённых попыток за 7 дней";
            EmptyText.Visibility = Visibility.Visible;
            return;
        }
        EmptyText.Visibility = Visibility.Collapsed;
        DrawSeries(left, top, width, height, maximum, value => value.Attempts, ResourceBrush("Accent", Brushes.Green));
        DrawSeries(left, top, width, height, maximum, value => value.Correct, ResourceBrush("TextSecondary", Brushes.Gray));
    }

    private void DrawSeries(double left, double top, double width, double height, double maximum,
        Func<LineValue, double> selector, Brush brush)
    {
        var points = new PointCollection();
        var coordinates = new List<Point>();
        for (var index = 0; index < _lines.Count; index++)
        {
            var x = left + width * index / Math.Max(1, _lines.Count - 1);
            var y = top + height - Math.Clamp(selector(_lines[index]) / maximum, 0, 1) * height;
            var point = new Point(x, y);
            points.Add(point);
            coordinates.Add(point);
        }
        Plot.Children.Add(new Polyline
        {
            Points = points,
            Stroke = brush,
            StrokeThickness = 3,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round
        });
        foreach (var point in coordinates)
        {
            Plot.Children.Add(new Ellipse
            {
                Width = 9, Height = 9,
                Fill = ResourceBrush("CardBackground", Brushes.White),
                Stroke = brush,
                StrokeThickness = 2
            }.Also(ellipse => { Canvas.SetLeft(ellipse, point.X - 4.5); Canvas.SetTop(ellipse, point.Y - 4.5); }));
        }
    }

    private TextBlock MakeText(string text, double width, double height) => new()
    {
        Text = text,
        Width = width,
        Height = height,
        FontSize = 11,
        FontFamily = TryFindResource("PremiumFontFamily") as FontFamily ?? new FontFamily("Segoe UI"),
        Foreground = ResourceBrush("TextSecondary", Brushes.Gray),
        TextAlignment = TextAlignment.Center,
        TextWrapping = TextWrapping.NoWrap,
        VerticalAlignment = VerticalAlignment.Top,
        IsHitTestVisible = false
    };

    private Brush ResourceBrush(string key, Brush fallback) =>
        TryFindResource(key) as Brush ?? Application.Current?.TryFindResource(key) as Brush ?? fallback;

    private Brush BrushFromHex(string colorHex)
    {
        try { return new SolidColorBrush((Color)ColorConverter.ConvertFromString(colorHex)); }
        catch (FormatException) { return ResourceBrush("Accent", Brushes.Green); }
    }

    private enum ChartMode { Bars, Lines }
    private sealed record BarValue(string Label, double Value, string ColorHex);
    private sealed record LineValue(string Label, double Attempts, double Correct);
}

internal static class AnalyticsChartElementExtensions
{
    public static T Also<T>(this T element, Action<T> configure) where T : UIElement
    {
        configure(element);
        return element;
    }
}
