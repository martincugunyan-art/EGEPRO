using System.Windows;
using EgeUltra.Core.Models;

namespace EgeUltra.App.Services;

public sealed class ThemeService
{
    private readonly ResourceDictionary _dark = new() { Source = new Uri("/EGE80Plus;component/Themes/Dark.xaml", UriKind.Relative) };
    private readonly ResourceDictionary _light = new() { Source = new Uri("/EGE80Plus;component/Themes/Light.xaml", UriKind.Relative) };
    private readonly ResourceDictionary _contrast = new() { Source = new Uri("/EGE80Plus;component/Themes/HighContrast.xaml", UriKind.Relative) };
    private ResourceDictionary? _current;

    public void Apply(ThemeKind theme, bool highContrast = false)
    {
        var selected = highContrast || theme == ThemeKind.HighContrast ? _contrast : theme == ThemeKind.Light ? _light : _dark;
        if (_current is not null) Application.Current.Resources.MergedDictionaries.Remove(_current);
        Application.Current.Resources.MergedDictionaries.Add(selected);
        _current = selected;
    }
}
