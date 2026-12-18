using System.ComponentModel;
using System.Windows.Controls;
using EgeUltra.App.ViewModels;
namespace EgeUltra.App.Views;
public partial class ProgressView : UserControl
{
    public ProgressView() { InitializeComponent(); DataContextChanged += OnDataContextChanged; }
    private void OnDataContextChanged(object sender, System.Windows.DependencyPropertyChangedEventArgs args)
    {
        if (args.OldValue is ProgressViewModel oldVm) oldVm.PropertyChanged -= OnVmPropertyChanged;
        if (args.NewValue is ProgressViewModel newVm) { newVm.PropertyChanged += OnVmPropertyChanged; UpdateGraph(newVm); }
    }
    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs args) { if (args.PropertyName == nameof(ProgressViewModel.ScoreHistory) && sender is ProgressViewModel vm) UpdateGraph(vm); }
    private void UpdateGraph(ProgressViewModel vm) => ScoreGraph.SetScoreHistory(vm.ScoreHistory.Select(item => (item.Date, item.Score)));
}
