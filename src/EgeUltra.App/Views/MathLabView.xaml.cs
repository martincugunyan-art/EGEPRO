using System.ComponentModel;
using System.Windows.Controls;
using EgeUltra.App.ViewModels;
namespace EgeUltra.App.Views;
public partial class MathLabView : UserControl
{
    public MathLabView() { InitializeComponent(); DataContextChanged += OnDataContextChanged; }
    private void OnDataContextChanged(object sender, System.Windows.DependencyPropertyChangedEventArgs args)
    {
        if (args.OldValue is MathLabViewModel oldVm) oldVm.PropertyChanged -= OnVmPropertyChanged;
        if (args.NewValue is MathLabViewModel newVm) { newVm.PropertyChanged += OnVmPropertyChanged; UpdateGraph(newVm); }
    }
    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs args) { if (args.PropertyName == nameof(MathLabViewModel.Points) && sender is MathLabViewModel vm) UpdateGraph(vm); }
    private void UpdateGraph(MathLabViewModel vm) => FunctionGraph.SetPoints(vm.Points.Select(point => (point.X, point.Y)), vm.Expression);
}
