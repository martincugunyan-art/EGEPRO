using System.Windows.Controls;
using EgeUltra.App.ViewModels;
namespace EgeUltra.App.Views;
public partial class SettingsView : UserControl
{
    public SettingsView() { InitializeComponent(); ApiKeyBox.PasswordChanged += (_, _) => { if (DataContext is SettingsViewModel vm) vm.ApiKey = ApiKeyBox.Password; }; DataContextChanged += (_, _) => ApiKeyBox.Password = string.Empty; }
}
