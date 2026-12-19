using System.Windows.Controls;
using EgeUltra.Visualization.Graphs;

namespace EgeUltra.Visualization.Controls;

public partial class GraphView : UserControl
{
    private readonly GraphViewModel _viewModel = new();

    public GraphView()
    {
        InitializeComponent();
        DataContext = _viewModel;
    }

    public void SetPoints(IEnumerable<(double X, double Y)> points, string title = "График", bool connect = true)
    {
        var materialized = points.ToArray();
        _viewModel.SetPoints(materialized, title, connect);
        DataContext = null;
        DataContext = _viewModel;
        EmptyText.Visibility = materialized.Length == 0 ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
    }

    public void SetScoreHistory(IEnumerable<(DateTime Date, int Score)> values)
    {
        var materialized = values.ToArray();
        _viewModel.SetScoreHistory(materialized);
        DataContext = null;
        DataContext = _viewModel;
        EmptyText.Visibility = materialized.Length == 0 ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
    }
}
