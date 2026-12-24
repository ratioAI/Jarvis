using System;
using System.Windows;

namespace Jarvis.Preview;

/// <summary>
/// Trägt nur die Ressourcen der Konsole. Die echte App-Klasse taugt dafür nicht: WPF ruft ihr OnStartup schon beim ersten
/// Durchlauf des Dispatchers auf, auch ohne Run, und neben jeder Szene liefe die Konsole mit den echten Einstellungen an.
/// </summary>
internal sealed class PreviewApp : Application
{
    /// <summary>Dieselben Dateien in derselben Reihenfolge wie in App.xaml.</summary>
    private static readonly string[] ThemeFiles = ["Colors.xaml", "Typography.xaml", "Controls.xaml"];

    public PreviewApp()
    {
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        foreach (string file in ThemeFiles)
        {
            var source = new Uri($"/Jarvis;component/Theme/{file}", UriKind.Relative);
            Resources.MergedDictionaries.Add(new ResourceDictionary { Source = source });
        }
    }
}
