using System.ComponentModel;
using System.Windows.Controls;
using EgeUltra.App.ViewModels;

namespace EgeUltra.App.Views;

public partial class DashboardView : UserControl
{
    public DashboardView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, System.Windows.DependencyPropertyChangedEventArgs args)
    {
        if (args.OldValue is DashboardViewModel oldViewModel) oldViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        if (args.NewValue is DashboardViewModel newViewModel)
        {
            newViewModel.PropertyChanged += OnViewModelPropertyChanged;
            UpdateCharts(newViewModel);
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (sender is DashboardViewModel viewModel &&
            args.PropertyName is nameof(DashboardViewModel.Snapshot) or nameof(DashboardViewModel.AttemptTrend))
            UpdateCharts(viewModel);
    }

    private void UpdateCharts(DashboardViewModel viewModel)
    {
        MasteryChart.SetSubjectMastery(viewModel.Snapshot?.Subjects.Select(subject =>
            (subject.Title, subject.Mastery, subject.ColorHex)) ?? Enumerable.Empty<(string, double, string)>());
        AttemptChart.SetAttemptTrend(viewModel.AttemptTrend.Select(point =>
            (point.Label, (double)point.Attempts, (double)point.CorrectAttempts)));
    }
}
