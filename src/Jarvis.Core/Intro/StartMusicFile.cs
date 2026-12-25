using System.Runtime.InteropServices;
using Jarvis.Core.Diagnostics;

namespace Jarvis.Core.Intro;

/// <summary>
/// Öffnet die Startmusik so, dass jeder erwartbare Fehler das Intro nur stumm macht. Die Datei liegt außerhalb der
/// Konsole und kann jederzeit fehlen, kaputt oder kopiergeschützt sein, und am Konsolen-PC fehlt manchmal das Audiogerät.
/// </summary>
public static class StartMusicFile
{
    private static readonly TimeSpan OutputPatience = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan OutputPause = TimeSpan.FromMilliseconds(250);

    /// <summary>Ohne gewählte Datei läuft das Intro still, ohne Protokolleintrag, weil das kein Fehler ist.</summary>
    public static T? TryOpen<T>(string? path, Func<string, T> open, FileLog log) where T : class
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        if (!File.Exists(path))
        {
            log.Write($"Startmusik nicht abgespielt: {path} fehlt");
            return null;
        }
        try
        {
            return open(path);
        }
        catch (Exception ex) when (IsPlaybackFailure(ex))
        {
            log.Write($"Startmusik nicht abgespielt ({Path.GetFileName(path)}): {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// Wartet auf ein Ausgabegerät, weil Windows es gleich nach dem Hochfahren manchmal noch nicht erkannt hat. Kommt keins,
    /// meldet erst das Öffnen den Fehler.
    /// </summary>
    public static void WaitForOutput(Func<bool> isReady, Action<TimeSpan> pause)
    {
        for (var waited = TimeSpan.Zero; waited < OutputPatience && !IsOutputReady(isReady); waited += OutputPause) pause(OutputPause);
    }

    private static bool IsOutputReady(Func<bool> isReady)
    {
        try
        {
            return isReady();
        }
        // Solange der Audiodienst noch startet, scheitert schon die Frage nach dem Gerät.
        catch (COMException)
        {
            return false;
        }
    }

    /// <summary>
    /// Media Foundation und WASAPI melden kaputte und geschützte Dateien und fehlende Geräte als COM-Fehler, Lesefehler
    /// mitten in der Datei als InvalidOperationException. Andere Ausnahmen sind Fehler im Code und sollen sichtbar bleiben.
    /// </summary>
    private static bool IsPlaybackFailure(Exception ex) =>
        ex is COMException or IOException or UnauthorizedAccessException or InvalidOperationException or FormatException;
}
