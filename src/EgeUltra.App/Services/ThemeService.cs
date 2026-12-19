using System.Windows;
using EgeUltra.Core.Models;

namespace EgeUltra.App.Services;

public sealed class ThemeService
{
    private readonly ResourceDictionary _dark = new() { Source = new Uri("/EGE80Plus;component/Themes/Dark.xaml", UriKind.Relative) };
    private readonly ResourceDictionary _light = new() { Source = new Uri("/EGE80Plus;component/Themes/Light.xaml", UriKind.Relative) };
    private readonly ResourceDictionary _contrast = new() { Source = new Uri("/EGE80Plus;component/Themes/HighContrast.xaml", UriKind.Relative) };

    /// <summary>
    /// The redesigned product is light-first: startup never restores an older dark preference
    /// from saved settings. An explicit choice in Settings still applies for the session.
    /// </summary>
    public void ApplyStartup() => Apply(ThemeKind.Light);

    public void Apply(ThemeKind theme, bool highContrast = false)
    {
        var selected = highContrast || theme == ThemeKind.HighContrast ? _contrast : theme == ThemeKind.Light ? _light : _dark;
        var dictionaries = Application.Current.Resources.MergedDictionaries;
        // App.xaml supplies Light for design-time/startup. Remove every theme instance,
        // including that initial instance, so switching themes never leaves stale brushes.
        for (var index = dictionaries.Count - 1; index >= 0; index--)
        {
            if (IsThemeDictionary(dictionaries[index])) dictionaries.RemoveAt(index);
        }
        dictionaries.Add(selected);
    }

    private static bool IsThemeDictionary(ResourceDictionary dictionary)
    {
        var source = dictionary.Source?.OriginalString;
        return source is not null &&
            (source.EndsWith("/Themes/Light.xaml", StringComparison.OrdinalIgnoreCase) ||
             source.EndsWith("/Themes/Dark.xaml", StringComparison.OrdinalIgnoreCase) ||
             source.EndsWith("/Themes/HighContrast.xaml", StringComparison.OrdinalIgnoreCase));
    }
}
