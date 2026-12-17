namespace Jarvis.Core.Intro;

/// <summary>
/// Zustand aller Intro-Elemente zu einem Zeitpunkt; Anteile laufen von 0 bis 1, RingTurn zählt Umdrehungen. Die Scanlinie
/// steht bei 0 und 1 außerhalb des Schriftzugs und ist nur dazwischen zu sehen.
/// </summary>
public readonly record struct IntroFrame(
    int CountInLit,
    int CountInTotal,
    double CoreGlow,
    double Flash,
    double RingsDraw,
    double RingTurn,
    double GridDraw,
    double SystemsReveal,
    double NameReveal,
    double ScanLine,
    double GreetingOpacity,
    double Exit,
    bool IsFinished);

/// <summary>
/// Berechnet das Intro als reine Funktion der Zeit. So folgt das Bild genau der Audioposition, und die Vorschau kann
/// jeden Zeitpunkt zeichnen, ohne das Intro abzuspielen.
/// </summary>
public sealed class IntroTimeline
{
    private static readonly TimeSpan FallbackIgnition = TimeSpan.FromMilliseconds(1200);
    /// <summary>Ein Einsatz nach so langer Zeit ist eher ein Irrtum der Erkennung als ein langer Einzähler.</summary>
    private static readonly TimeSpan MaxIgnition = TimeSpan.FromSeconds(8);
    private const int EvenCountInTicks = 8;
    private const double CountInGlow = 0.5;
    private const double TurnsPerSecond = 0.08;
    private const double SpinUpTurns = 0.25;
    private const double EaseExponent = 3;

    private static readonly TimeSpan CoreBloomLength = TimeSpan.FromMilliseconds(400);
    private static readonly TimeSpan FlashLength = TimeSpan.FromMilliseconds(600);
    private static readonly TimeSpan RingsDrawLength = TimeSpan.FromMilliseconds(1200);
    private static readonly TimeSpan SpinUpLength = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan SystemsStart = TimeSpan.FromMilliseconds(400);
    private static readonly TimeSpan SystemsEnd = TimeSpan.FromMilliseconds(3500);
    private static readonly TimeSpan GridDrawLength = TimeSpan.FromMilliseconds(1500);
    private static readonly TimeSpan NameStart = TimeSpan.FromMilliseconds(3500);
    private static readonly TimeSpan NameRevealLength = TimeSpan.FromMilliseconds(1200);
    /// <summary>Die Zeichen erscheinen knapp hinter der Scanlinie, damit sie aussehen wie von ihr geschrieben.</summary>
    private static readonly TimeSpan ScanLead = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan GreetingStart = TimeSpan.FromMilliseconds(4500);
    private static readonly TimeSpan GreetingFadeLength = TimeSpan.FromMilliseconds(600);
    private static readonly TimeSpan ExitStart = TimeSpan.FromMilliseconds(5500);
    private static readonly TimeSpan ExitLength = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan SkipLength = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan StillEnd = TimeSpan.FromMilliseconds(1500);
    private static readonly TimeSpan StillExitLength = TimeSpan.FromMilliseconds(500);

    private readonly bool _isMotionReduced;
    private readonly IReadOnlyList<TimeSpan> _beats = [];
    private readonly TimeSpan _exitStart;
    private readonly TimeSpan _exitLength;
    private TimeSpan? _skippedAt;
    private double _exitAtSkip;

    /// <summary>Ohne Bewegung gibt es keinen Aufbau: alles steht ab 0 s da und blendet nach kurzer Zeit aus.</summary>
    public IntroTimeline(MusicCues? cues, bool isMotionReduced)
    {
        _isMotionReduced = isMotionReduced;
        if (isMotionReduced)
        {
            _exitStart = StillEnd - StillExitLength;
            _exitLength = StillExitLength;
        }
        else
        {
            (Ignition, _beats) = ReadCues(cues);
            _exitStart = Ignition + ExitStart;
            _exitLength = ExitLength;
        }
        End = _exitStart + _exitLength;
    }

    /// <summary>Erster großer Einsatz der Musik; ab hier laufen alle Phasen.</summary>
    public TimeSpan Ignition { get; }

    public TimeSpan End { get; private set; }

    /// <param name="time">Zeit seit dem Start der Musik; ohne Musik seit dem Start der Zeitleiste.</param>
    public IntroFrame ComputeFrame(TimeSpan time)
    {
        double exit = ComputeExit(time);
        bool isFinished = time >= End;
        if (_isMotionReduced)
        {
            return new IntroFrame(
                CountInLit: EvenCountInTicks, CountInTotal: EvenCountInTicks, CoreGlow: 1, Flash: 0, RingsDraw: 1,
                RingTurn: 0, GridDraw: 1, SystemsReveal: 1, NameReveal: 1, ScanLine: 1, GreetingOpacity: 1, Exit: exit,
                IsFinished: isFinished);
        }

        // Beim Überspringen friert der Aufbau ein, damit während des Ausblendens nichts Neues mehr einläuft.
        TimeSpan build = _skippedAt is { } skip && time > skip ? skip : time;
        int total = _beats.Count > 0 ? _beats.Count : EvenCountInTicks;
        int lit = CountLitTicks(build);
        TimeSpan nameStart = Ignition + NameStart;
        return new IntroFrame(
            CountInLit: lit,
            CountInTotal: total,
            CoreGlow: ComputeCoreGlow(build, lit, total),
            Flash: build < Ignition ? 0 : 1 - EaseOutProgress(ComputeProgress(build, Ignition, FlashLength)),
            RingsDraw: EaseOutProgress(ComputeProgress(build, Ignition, RingsDrawLength)),
            RingTurn: ComputeRingTurn(time),
            GridDraw: EaseOutProgress(ComputeProgress(build, Ignition + SystemsStart, GridDrawLength)),
            // Schrift läuft linear ein, damit jedes Zeichen gleich lange braucht wie bei einer Schreibmaschine.
            SystemsReveal: ComputeProgress(build, Ignition + SystemsStart, SystemsEnd - SystemsStart),
            NameReveal: ComputeProgress(build, nameStart + ScanLead, NameRevealLength),
            ScanLine: ComputeProgress(build, nameStart, NameRevealLength),
            GreetingOpacity: EaseOutProgress(ComputeProgress(build, Ignition + GreetingStart, GreetingFadeLength)),
            Exit: exit,
            IsFinished: isFinished);
    }

    /// <summary>
    /// Ein Überspringen, das später enden würde als das Intro, ändert nichts; sonst verlängerte ein Druck kurz vor
    /// Schluss das Intro.
    /// </summary>
    public void SkipAt(TimeSpan time)
    {
        if (time + SkipLength >= End) return;
        _exitAtSkip = ComputeExit(time);
        _skippedAt = time;
        End = time + SkipLength;
    }

    /// <summary>Ein zu später oder fehlender Einsatz macht auch die erkannten Schläge davor fraglich.</summary>
    private static (TimeSpan Ignition, IReadOnlyList<TimeSpan> Beats) ReadCues(MusicCues? cues)
    {
        if (cues?.FirstHit is { } hit && hit <= MaxIgnition) return (hit, cues.CountIn);
        return (FallbackIgnition, []);
    }

    private int CountLitTicks(TimeSpan time)
    {
        if (_beats.Count == 0) return CountEvenTicks(time);
        int lit = 0;
        for (int i = 0; i < _beats.Count; i++)
        {
            if (_beats[i] <= time) lit++;
        }
        return lit;
    }

    /// <summary>Ohne erkannte Schläge laufen die Striche gleichmäßig bis zur Zündung, damit die Wartezeit sichtbar wird.</summary>
    private int CountEvenTicks(TimeSpan time)
    {
        if (time >= Ignition) return EvenCountInTicks;
        if (time <= TimeSpan.Zero) return 0;
        return (int)(time.Ticks * EvenCountInTicks / Ignition.Ticks);
    }

    /// <summary>Der Lichtpunkt wird mit jedem Schlag heller und blüht erst bei der Zündung ganz auf.</summary>
    private double ComputeCoreGlow(TimeSpan time, int lit, int total)
    {
        if (time < Ignition) return CountInGlow * lit / total;
        return CountInGlow + (1 - CountInGlow) * EaseOutProgress(ComputeProgress(time, Ignition, CoreBloomLength));
    }

    /// <summary>Nach der Zündung drehen die Ringe erst schnell an und laufen dann gleichmäßig weiter.</summary>
    private double ComputeRingTurn(TimeSpan time)
    {
        if (time <= Ignition) return 0;
        double steady = (time - Ignition).TotalSeconds * TurnsPerSecond;
        return steady + SpinUpTurns * EaseOutProgress(ComputeProgress(time, Ignition, SpinUpLength));
    }

    /// <summary>Nach dem Überspringen läuft der Übergang von seinem Stand aus weiter, damit nichts zurückspringt.</summary>
    private double ComputeExit(TimeSpan time)
    {
        if (_skippedAt is not { } skip || time < skip) return EaseOutProgress(ComputeProgress(time, _exitStart, _exitLength));
        return _exitAtSkip + (1 - _exitAtSkip) * EaseOutProgress(ComputeProgress(time, skip, SkipLength));
    }

    private static double ComputeProgress(TimeSpan time, TimeSpan start, TimeSpan length) =>
        Math.Clamp((time - start) / length, 0, 1);

    /// <summary>Kubisch: schneller Anfang und weiches Ende, so wirken Linien und Blenden wie eingerastet.</summary>
    private static double EaseOutProgress(double progress) => 1 - Math.Pow(1 - progress, EaseExponent);
}
