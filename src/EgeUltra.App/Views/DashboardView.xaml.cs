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
        var snapshot = viewModel.Snapshot;
        var mastery = snapshot is null
            ? Array.Empty<(string, double)>()
            : snapshot.Subjects.Select(subject => (subject.Title, subject.Mastery)).ToArray();
        var hasAttempts = snapshot is not null && snapshot.Subjects.Any(subject => subject.Attempts > 0);
        MasteryChart.SetSubjectMastery(mastery, hasAttempts);
        AttemptChart.SetAttemptTrend(viewModel.AttemptTrend.Select(point =>
            (point.Label, (double)point.Attempts, (double)point.CorrectAttempts)));
    }
}
