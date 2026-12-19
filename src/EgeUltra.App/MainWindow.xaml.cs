using System.ComponentModel;
using System.Windows;
using System.Windows.Media.Animation;
using System.Windows.Media;
using EgeUltra.App.ViewModels;

namespace EgeUltra.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs args)
    {
        if (args.OldValue is MainViewModel oldModel) oldModel.PropertyChanged -= OnMainPropertyChanged;
        if (args.NewValue is MainViewModel newModel)
        {
            newModel.PropertyChanged += OnMainPropertyChanged;
            ApplyScale(newModel);
        }
    }

    private void OnMainPropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (sender is not MainViewModel model) return;
        if (args.PropertyName == nameof(MainViewModel.CurrentViewModel))
        {
            if (model.Profile?.AnimationsEnabled == true && !model.Profile.ReduceMotion)
            {
                PageHost.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)));
                var transform = PageHost.RenderTransform as TranslateTransform ?? new TranslateTransform();
                PageHost.RenderTransform = transform;
                transform.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(260)));
            }
            ApplyScale(model);
        }
        if (args.PropertyName == nameof(MainViewModel.Profile)) ApplyScale(model);
    }

    private void ApplyScale(MainViewModel model)
    {
        var scale = model.Profile?.FontScale ?? 1.0;
        RootGrid.LayoutTransform = new System.Windows.Media.ScaleTransform(scale, scale);
    }
}
