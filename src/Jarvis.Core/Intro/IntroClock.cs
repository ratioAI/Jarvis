namespace Jarvis.Core.Intro;

/// <summary>
/// Uhr des Intros: folgt der Audioposition, solange die Musik spielt, und zählt danach mit der Systemuhr weiter.
/// Sonst bliebe das Intro stehen, wenn das Lied kürzer ist, das Audiogerät wegfällt oder hängt oder die Musik
/// ausgeblendet wird. Unter der eigenen Sperre wird nur gerechnet, deshalb darf jeder Thread die Uhr jederzeit umschalten.
/// </summary>
public sealed class IntroClock
{
    /// <summary>Bis zum ersten Ton darf es länger dauern, weil manches Gerät nach dem Start erst anlaufen muss.</summary>
    private static readonly TimeSpan FirstSoundLimit = TimeSpan.FromSeconds(1);
    /// <summary>Weit über jeder Lesepause der Ausgabe, aber kurz genug, dass ein Stocken im Intro kaum auffällt.</summary>
    private static readonly TimeSpan StallLimit = TimeSpan.FromMilliseconds(500);

    private readonly object _lock = new();
    private readonly TimeProvider _time;
    private TimeSpan _audioPosition;
    private long? _advancedAt;
    private long? _switchedAt;
    private bool _hasStalled;

    public IntroClock(TimeProvider time) => _time = time;

    /// <summary>Hat die Uhr umgeschaltet, weil die Audioposition zu lange stillstand?</summary>
    public bool HasStalled
    {
        get
        {
            lock (_lock) return _hasStalled;
        }
    }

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
    /// Audioposition mehr, denn die Ausgabe kann dann noch veraltete Werte liefern. Steht die Position zu lange still,
    /// schaltet die Uhr selbst um, weil eine hängende Ausgabe keinen Fehler meldet.
    /// </summary>
    public void TakeAudioPosition(TimeSpan played)
    {
        lock (_lock)
        {
            if (_switchedAt is not null) return;
            long now = _time.GetTimestamp();
            if (played > _audioPosition)
            {
                _audioPosition = played;
                _advancedAt = now;
                return;
            }
            _advancedAt ??= now;
            var limit = _audioPosition == TimeSpan.Zero ? FirstSoundLimit : StallLimit;
            if (_time.GetElapsedTime(_advancedAt.Value, now) < limit) return;
            _switchedAt = now;
            _hasStalled = true;
        }
    }

    /// <summary>Spätere Aufrufe ändern nichts, weil Ausblenden, Liedende und Freigeben nacheinander kommen und der erste Moment zählt.</summary>
    public void SwitchToSystemClock()
    {
        lock (_lock) _switchedAt ??= _time.GetTimestamp();
    }
}
