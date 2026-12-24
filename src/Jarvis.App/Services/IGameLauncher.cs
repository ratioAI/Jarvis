using System;
using System.Threading.Tasks;
using Jarvis.Core.Library;

namespace Jarvis.App.Services;

/// <summary>Startet Spiele und verfolgt, ob gerade eines läuft.</summary>
public interface IGameLauncher
{
    GameEntry? RunningGame { get; }
    DateTimeOffset? RunningSince { get; }

    /// <summary>Ein Spiel wurde gestartet oder ist beendet. Kommt auf dem UI-Thread.</summary>
    event Action? RunningGameChanged;

    /// <summary>Startet ein Spiel; läuft es schon, kommt sein Fenster wieder nach vorn.</summary>
    Task LaunchAsync(GameEntry game);

    /// <summary>Holt das laufende Spiel wieder nach vorn; false, wenn keines läuft oder es kein Fenster zeigt.</summary>
    Task<bool> ResumeRunningGameAsync();

    /// <summary>Beendet das laufende Spiel: erst das Fenster schließen, nach einer Frist die Prozesse.</summary>
    Task StopRunningGameAsync();
}

public enum BrowserMode
{
    Normal,
    /// <summary>Für TV-Oberflächen wie youtube.com/tv: kein Zeiger, das Steuerkreuz sendet Pfeiltasten.</summary>
    Tv,
}

public interface IBrowserService
{
    /// <summary>Öffnet den Browser; ohne Adresse die Startseite mit Suchfeld und Schnellkacheln.</summary>
    void Open(string? url = null, BrowserMode mode = BrowserMode.Normal);

    /// <summary>Seit dem Start der Konsole geöffnet; seine Tabs bleiben dann auch im Hintergrund erhalten.</summary>
    bool IsOpen { get; }

    /// <summary>Ein Tab spielt Ton ab, vielleicht im Hintergrund.</summary>
    bool IsPlayingSound { get; }
}

/// <summary>Bildschirmtastatur außerhalb des Browsers (über Spielen und Launchern).</summary>
public interface IKeyboardService
{
    bool IsSystemKeyboardOpen { get; }
    void ShowSystemKeyboard();
    void HideSystemKeyboard();
}
