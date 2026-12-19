using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using EgeUltra.App.ViewModels;

namespace EgeUltra.App.Views;

public partial class SettingsView : UserControl
{
    private SettingsViewModel? _viewModel;

    public SettingsView()
    {
        InitializeComponent();
        ApiKeyBox.PasswordChanged += OnPasswordChanged;
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object? sender, DependencyPropertyChangedEventArgs args)
    {
        if (_viewModel is not null) _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _viewModel = args.NewValue as SettingsViewModel;
        if (_viewModel is not null) _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        ApiKeyBox.Password = string.Empty;
    }

    private void OnPasswordChanged(object? sender, RoutedEventArgs args)
    {
        if (DataContext is SettingsViewModel viewModel) viewModel.ApiKey = ApiKeyBox.Password;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(SettingsViewModel.ApiKey) &&
            _viewModel?.ApiKey == string.Empty && ApiKeyBox.Password.Length > 0)
        {
            ApiKeyBox.Password = string.Empty;
        }
    }
}
