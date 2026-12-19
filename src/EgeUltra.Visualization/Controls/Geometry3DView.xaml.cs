using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Media3D;
using EgeUltra.Mathematics.Geometry;
using EgeUltra.Visualization.Geometry3D;

namespace EgeUltra.Visualization.Controls;

public partial class Geometry3DView : UserControl
{
    private ModelVisual3D? _model;

    public static readonly DependencyProperty ShapeProperty = DependencyProperty.Register(nameof(Shape), typeof(SolidKind), typeof(Geometry3DView), new PropertyMetadata(SolidKind.Cube, OnGeometryChanged));
    public static readonly DependencyProperty SizeProperty = DependencyProperty.Register(nameof(Size), typeof(double), typeof(Geometry3DView), new PropertyMetadata(2.0, OnGeometryChanged));
    public static readonly DependencyProperty SecondarySizeProperty = DependencyProperty.Register(nameof(SecondarySize), typeof(double), typeof(Geometry3DView), new PropertyMetadata(2.0, OnGeometryChanged));
    public static readonly DependencyProperty GeometryHeightProperty = DependencyProperty.Register(nameof(GeometryHeight), typeof(double), typeof(Geometry3DView), new PropertyMetadata(2.0, OnGeometryChanged));

    public Geometry3DView()
    {
        InitializeComponent();
        Viewport.Camera = new PerspectiveCamera(new Point3D(5, -7, 5), new Vector3D(-5, 7, -5), new Vector3D(0, 0, 1), 45);
        Loaded += (_, _) => Rebuild();
    }

    public SolidKind Shape { get => (SolidKind)GetValue(ShapeProperty); set => SetValue(ShapeProperty, value); }
    public double Size { get => (double)GetValue(SizeProperty); set => SetValue(SizeProperty, value); }
    public double SecondarySize { get => (double)GetValue(SecondarySizeProperty); set => SetValue(SecondarySizeProperty, value); }
    public double GeometryHeight { get => (double)GetValue(GeometryHeightProperty); set => SetValue(GeometryHeightProperty, value); }

    private static void OnGeometryChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        if (sender is Geometry3DView view && view.IsLoaded) view.Rebuild();
    }

    public void Rebuild()
    {
        if (_model is not null) Viewport.Children.Remove(_model);
        _model = GeometryMeshFactory.Create(Shape, Size, SecondarySize, GeometryHeight);
        Viewport.Children.Add(_model);
    }
}
