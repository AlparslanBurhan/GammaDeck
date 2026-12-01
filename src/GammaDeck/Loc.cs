using System;
using System.Globalization;
using System.Linq;
using System.Windows;

namespace GammaDeck;

/// <summary>Swaps the Lang/Strings.{lang}.xaml dictionary; XAML uses DynamicResource keys.</summary>
internal static class Loc
{
    public static string Language { get; private set; } = "en";

    public static string SystemDefault() =>
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr" ? "tr" : "en";

    public static void Apply(string language)
    {
        Language = language == "tr" ? "tr" : "en";
        var dicts = Application.Current.Resources.MergedDictionaries;
        var fresh = new ResourceDictionary
        {
            Source = new Uri($"pack://application:,,,/GammaDeck;component/Lang/Strings.{Language}.xaml", UriKind.Absolute),
        };
        var old = dicts.FirstOrDefault(d => d.Source?.OriginalString.Contains("Strings.") == true);
        if (old != null) dicts[dicts.IndexOf(old)] = fresh;
        else dicts.Add(fresh);
    }

    public static string T(string key) => Application.Current.TryFindResource(key) as string ?? key;
}
