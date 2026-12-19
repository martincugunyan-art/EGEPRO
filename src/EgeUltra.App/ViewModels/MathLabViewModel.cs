using EgeUltra.Mathematics.Geometry;
using EgeUltra.Mathematics.Graphing;

namespace EgeUltra.App.ViewModels;

public sealed class MathLabViewModel : ViewModelBase
{
    private readonly FunctionGraphCalculator _graphs;
    private readonly SolidGeometryCalculator _geometry;
    private string _expression = "x^2";
    private double _minX = -10;
    private double _maxX = 10;
    private double _pointX = 2;
    private string _otherExpression = "2*x+1";
    private string _calculationResult = string.Empty;
    private IReadOnlyList<GraphPoint> _points = Array.Empty<GraphPoint>();
    private SolidKind _selectedShape = SolidKind.Cube;
    private double _size = 2;
    private double _secondarySize = 2;
    private double _geometryHeight = 2;
    private SolidMeasurement? _measurement;

    public MathLabViewModel(FunctionGraphCalculator graphs, SolidGeometryCalculator geometry)
    {
        _graphs = graphs; _geometry = geometry;
        BuildGraphCommand = SafeCommand(BuildGraphAsync);
        CalculateCommand = new RelayCommand(() => RunSafeSync(Calculate));
        ExtremaCommand = new RelayCommand(() => RunSafeSync(FindExtrema));
        IntersectionsCommand = new RelayCommand(() => RunSafeSync(FindIntersections));
        MeasureCommand = new RelayCommand(() => RunSafeSync(Measure));
    }

    public string Expression { get => _expression; set => SetProperty(ref _expression, value); }
    public double MinX { get => _minX; set => SetProperty(ref _minX, value); }
    public double MaxX { get => _maxX; set => SetProperty(ref _maxX, value); }
    public double PointX { get => _pointX; set => SetProperty(ref _pointX, value); }
    public string OtherExpression { get => _otherExpression; set => SetProperty(ref _otherExpression, value); }
    public string CalculationResult { get => _calculationResult; private set => SetProperty(ref _calculationResult, value); }
    public IReadOnlyList<GraphPoint> Points { get => _points; private set => SetProperty(ref _points, value); }
    public IReadOnlyList<SolidKind> Shapes => Enum.GetValues<SolidKind>();
    public SolidKind SelectedShape { get => _selectedShape; set => SetProperty(ref _selectedShape, value); }
    public double Size { get => _size; set => SetProperty(ref _size, Math.Max(0.1, value)); }
    public double SecondarySize { get => _secondarySize; set => SetProperty(ref _secondarySize, Math.Max(0.1, value)); }
    public double GeometryHeight { get => _geometryHeight; set => SetProperty(ref _geometryHeight, Math.Max(0.1, value)); }
    public SolidMeasurement? Measurement { get => _measurement; private set => SetProperty(ref _measurement, value); }
    public AsyncRelayCommand BuildGraphCommand { get; }
    public RelayCommand CalculateCommand { get; }
    public RelayCommand ExtremaCommand { get; }
    public RelayCommand IntersectionsCommand { get; }
    public RelayCommand MeasureCommand { get; }

    private async Task BuildGraphAsync()
    {
        Points = _graphs.BuildPoints(Expression, MinX, MaxX);
        CalculationResult = $"Построено {Points.Count} конечных точек. Численная производная и касательная используют пятиточечную формулу.";
        await Task.CompletedTask;
    }

    private void Calculate()
    {
        var derivative = _graphs.Derivative(Expression, PointX);
        var tangent = _graphs.Tangent(Expression, PointX);
        CalculationResult = $"f'({PointX}) ≈ {derivative:F5}\nКасательная: y = {tangent.Slope:F5}·x + {tangent.Intercept:F5}";
    }

    private void FindExtrema()
    {
        var extrema = _graphs.FindExtrema(Expression, MinX, MaxX);
        CalculationResult = extrema.Count == 0 ? "Смен знака производной в выбранном диапазоне не найдено." : string.Join("\n", extrema.Select(item => $"{item.Kind}: x≈{item.X:F4}, y≈{item.Y:F4}"));
    }

    private void FindIntersections()
    {
        var intersections = _graphs.FindIntersections(Expression, OtherExpression, MinX, MaxX);
        CalculationResult = intersections.Count == 0 ? "Пересечений со сменой знака разности не найдено." : string.Join("\n", intersections.Select(point => $"x≈{point.X:F5}; y≈{point.Y:F5}"));
    }

    private void Measure() => Measurement = _geometry.Measure(SelectedShape, Size, SecondarySize, GeometryHeight);

    private void RunSafeSync(Action action)
    {
        try { ErrorMessage = string.Empty; action(); }
        catch (Exception exception) { ErrorMessage = exception.Message; OnPropertyChanged(nameof(HasError)); }
    }
}
