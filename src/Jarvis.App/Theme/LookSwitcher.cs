using System;
using System.Linq;
using System.Windows;
using Jarvis.Core.Settings;

namespace Jarvis.App.Theme;

/// <summary>
/// Tauscht die Farbdatei der laufenden Oberfläche. Getauscht statt umgefärbt, weil WPF die Pinsel der App-Ressourcen
/// einfriert; was seine Farbe über DynamicResource oder SetResourceReference holt, zeigt die neue Fassung sofort.
/// </summary>
public static class LookSwitcher
{
    /// <summary>Daran ist die Farbdatei unter den eingebundenen Dateien zu erkennen.</summary>
    private const string MarkerKey = "WallBrush";

    public static void Apply(ConsoleLook look)
    {
        string file = look == ConsoleLook.Light ? "Colors.Light.xaml" : "Colors.xaml";
        var colors = new ResourceDictionary { Source = new Uri($"/Jarvis;component/Theme/{file}", UriKind.Relative) };
        var merged = Application.Current.Resources.MergedDictionaries;
        merged[merged.IndexOf(merged.First(dictionary => dictionary.Contains(MarkerKey)))] = colors;
    }
}
