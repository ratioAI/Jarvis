namespace Jarvis.Core.Watchdog;

/// <summary>Woran Konsole und Wächter erkennen, dass in dieser Windows-Sitzung schon ein Wächter läuft.</summary>
public static class WatchdogInstance
{
    public const string MutexName = @"Local\Jarvis.Watchdog";

    /// <summary>Ohne Wächter startet niemand die Konsole wieder, z. B. wenn sie zum Entwickeln von Hand gestartet wurde.</summary>
    public static bool IsRunning()
    {
        if (!Mutex.TryOpenExisting(MutexName, out var mutex)) return false;
        mutex.Dispose();
        return true;
    }
}
