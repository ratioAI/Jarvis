namespace Jarvis.Core.Intro;

/// <summary>Was gerade für oder gegen Musik auf dem Startbildschirm spricht.</summary>
/// <param name="IsStreaming">Edge läuft, auch wenn die Konsole gerade davor steht.</param>
/// <param name="IsBrowserHeard">Der Browser ist zu sehen, oder einer seiner Tabs spielt im Hintergrund Ton.</param>
public readonly record struct MusicSituation(
    bool IsWanted, bool IsConsoleInFront, bool IsScreenBlank = false, bool IsGameRunning = false, bool IsStreaming = false,
    bool IsBrowserHeard = false);

/// <summary>
/// Entscheidet, ob das Lied nach dem Start leise weiterläuft: nur solange die Konsole zu sehen ist und nichts anderes den Ton
/// braucht. Danach kommt es zurück, aber nicht für einen kurzen Augenblick zwischen zwei Fenstern. Die Zeiten zählen ab dem
/// Start von Windows, damit eine umgestellte Uhr die Musik nicht aufhält.
/// </summary>
public sealed class HomeMusicRule
{
    /// <summary>So lange muss es wieder ruhig sein, bevor die Musik zurückkommt.</summary>
    private static readonly TimeSpan ReturnDelay = TimeSpan.FromSeconds(3);
    /// <summary>So lange braucht höchstens, was gerade gestartet wurde, bis es zu sehen ist.</summary>
    private static readonly TimeSpan StartupLimit = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan FirstRetryDelay = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan LongestRetryDelay = TimeSpan.FromMinutes(10);

    private TimeSpan? _freeSince;
    private TimeSpan _quietUntil;
    private TimeSpan _failedAt;
    private TimeSpan _retryDelay;

    /// <summary>Etwas mit eigenem Ton startet gleich, auch wenn davon noch nichts zu sehen ist.</summary>
    public void MakeRoom(TimeSpan now) => _quietUntil = now + StartupLimit;

    /// <summary>
    /// Datei oder Gerät fehlt, etwa weil der Fernseher aus ist. Scheitert es gleich wieder, wächst der Abstand bis zum
    /// nächsten Versuch.
    /// </summary>
    public void ReportFailure(TimeSpan now)
    {
        bool isRepeated = now - _failedAt < 2 * _retryDelay;
        _retryDelay = isRepeated ? TimeSpan.FromTicks(Math.Min(2 * _retryDelay.Ticks, LongestRetryDelay.Ticks)) : FirstRetryDelay;
        _failedAt = now;
    }

    public bool ShouldPlay(TimeSpan now, MusicSituation situation, bool isPlaying)
    {
        bool isFree = situation is
        {
            IsWanted: true, IsConsoleInFront: true, IsScreenBlank: false, IsGameRunning: false, IsStreaming: false, IsBrowserHeard: false,
        };
        if (!isFree)
        {
            _freeSince = null;
            _retryDelay = TimeSpan.Zero;
            return false;
        }
        _freeSince ??= now;
        return now >= _quietUntil && now >= _failedAt + _retryDelay && (isPlaying || now - _freeSince >= ReturnDelay);
    }
}
