namespace Jarvis.Core.Intro;

/// <summary>
/// Uhr des Intros: folgt der Audioposition, solange die Musik spielt, und zählt danach mit der Systemuhr weiter.
/// Sonst bliebe das Intro stehen, wenn das Lied kürzer ist, das Audiogerät wegfällt oder die Musik ausgeblendet wird.
/// Unter der eigenen Sperre wird nur gerechnet, deshalb darf jeder Thread die Uhr jederzeit umschalten.
/// </summary>
public sealed class IntroClock
{
    private readonly object _lock = new();
    private readonly TimeProvider _time;
    private TimeSpan _audioPosition;
    private long? _switchedAt;

    public IntroClock(TimeProvider time) => _time = time;

    /// <summary>Zeit seit dem Start der Musik; sie läuft nie zurück.</summary>
    public TimeSpan Elapsed
    {
        get
        {
            lock (_lock) return _switchedAt is { } since ? _audioPosition + _time.GetElapsedTime(since) : _audioPosition;
        }
    }

    /// <summary>
    /// Kleinere Werte zählen nicht, weil WASAPI am Ende des Liedes null meldet. Nach dem Umschalten zählt keine
    /// Audioposition mehr, denn die Ausgabe kann dann noch veraltete Werte liefern.
    /// </summary>
    public void TakeAudioPosition(TimeSpan played)
    {
        lock (_lock)
        {
            if (_switchedAt is null && played > _audioPosition) _audioPosition = played;
        }
    }

    /// <summary>Ab jetzt zählt die Systemuhr ab der letzten Audioposition weiter; spätere Aufrufe ändern nichts.</summary>
    public void SwitchToSystemClock()
    {
        lock (_lock) _switchedAt ??= _time.GetTimestamp();
    }
}
