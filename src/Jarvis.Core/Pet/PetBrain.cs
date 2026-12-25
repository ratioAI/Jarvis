using Jarvis.Core.Settings;

namespace Jarvis.Core.Pet;

/// <summary>Was die Konsole gerade zeigt; daraus folgt, ob das Haustier zu sehen ist.</summary>
public readonly record struct PetSituation(bool IsHomeShown, bool IsConsoleInFront, bool IsScreenBlank);

/// <summary>
/// Das Bild für diesen Augenblick. Während einer Überblendung liegt <paramref name="Under"/> voll deckend unten
/// und <paramref name="Frame"/> mit der Deckkraft <paramref name="Mix"/> darüber; sonst ist Under null und Mix 1.
/// </summary>
public readonly record struct PetPicture(PetFrame Frame, PetFrame? Under, double Mix)
{
    /// <summary>Das Bild, auf das es sich zubewegt; null, solange es stillsteht.</summary>
    public PetFrame? Next { get; init; }
    /// <summary>Wie weit es auf dem Weg zu <see cref="Next"/> ist, von 0 bis kurz vor 1.</summary>
    public double Progress { get; init; }
}

/// <summary>
/// Entscheidet, welche Folge des Haustiers läuft und welches Bild jetzt zu sehen ist.
/// Führt die Bilduhr selbst, damit Fristen wie „schaut binnen einer halben Sekunde hoch“ ohne Oberfläche prüfbar sind.
/// Nicht threadsicher: Alle Aufrufe kommen vom UI-Thread.
/// </summary>
public sealed class PetBrain
{
    /// <summary>Erst nach so langer Pause dreht eine Eingabe den Kopf; wer durch Kacheln blättert, löst es nicht bei jedem Druck aus.</summary>
    public static readonly TimeSpan InputPause = TimeSpan.FromSeconds(20);
    /// <summary>So lange vor „Bildschirm aus“ legt sich das Haustier schlafen; Hinlegen und Einschlafen dauern bis zu 57 Sekunden.</summary>
    public static readonly TimeSpan SleepLead = TimeSpan.FromSeconds(60);
    /// <summary>Steht „Bildschirm aus“ auf „Nie“, schläft es nach dieser Ruhe trotzdem ein.</summary>
    public static readonly TimeSpan SleepWithoutBlanking = TimeSpan.FromMinutes(10);
    /// <summary>Der Fernseher braucht einige Sekunden, bis das Bild zurück ist; erst danach lohnt das Aufschrecken.</summary>
    public static readonly TimeSpan WakeDelay = TimeSpan.FromSeconds(3);
    public static readonly TimeSpan MinGaze = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan MaxGaze = TimeSpan.FromSeconds(4);
    /// <summary>So lange sitzt es, bis es sich wach hinlegt.</summary>
    public static readonly TimeSpan MinSitting = TimeSpan.FromSeconds(90);
    public static readonly TimeSpan MaxSitting = TimeSpan.FromSeconds(240);
    /// <summary>So lange liegt es wach, bis es sich wieder aufsetzt. Kürzer als im Sitzen: Dort gibt es nur eine kurze Schleife.</summary>
    public static readonly TimeSpan MinLying = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan MaxLying = TimeSpan.FromSeconds(75);
    /// <summary>So lange schläft es, bis es von selbst aufwacht.</summary>
    public static readonly TimeSpan MinNap = TimeSpan.FromMinutes(4);
    public static readonly TimeSpan MaxNap = TimeSpan.FromMinutes(12);
    /// <summary>Wer es so kurz nach dem letzten Aufschrecken noch einmal weckt, bekommt es wach.</summary>
    public static readonly TimeSpan StartleMemory = TimeSpan.FromMinutes(1);
    /// <summary>Liegt zwischen zwei Aufrufen mehr, hing die Oberfläche oder die Uhr wurde gestellt: Die Schleife beginnt neu.</summary>
    public static readonly TimeSpan MaxStep = TimeSpan.FromSeconds(1);
    /// <summary>So oft geht es spazieren oder spielt mit dem Ball, wenn es nach einer Weile etwas anderes tun will.</summary>
    public const double OutingShare = 0.35;
    /// <summary>So oft streckt es sich, nachdem es von selbst aufgewacht ist.</summary>
    public const double StretchShare = 0.5;
    /// <summary>Wird es innerhalb dieser Zeit müde, bricht es zu keinem Ausflug mehr auf; der längste dauert gut 22 Sekunden.</summary>
    public static readonly TimeSpan OutingLead = TimeSpan.FromSeconds(30);
    /// <summary>So lange genießt es ein Streicheln mindestens; jeder weitere Druck verlängert es.</summary>
    public static readonly TimeSpan StrokeLength = TimeSpan.FromSeconds(5);
    /// <summary>So lange schläft es nach dem Streicheln noch weiter, damit es nicht davon aufzuwachen scheint.</summary>
    public static readonly TimeSpan SleepAfterStroke = TimeSpan.FromMinutes(1);
    /// <summary>Über so viele Bilder blendet eine Reaktion in die laufende Folge ein (250 ms bei 12 Bildern je Sekunde).</summary>
    public const int FadeFrames = 3;
    public const int MinQuietLoops = 1;
    public const int MaxQuietLoops = 3;

    /// <summary>Kleine Bewegungen, die das Haustier von sich aus macht, mit ihrer Häufigkeit.</summary>
    private static readonly (string Name, int Weight)[] Fidgets =
    [
        (PetClips.Blink, 4),
        (PetClips.SlowBlink, 2),
        (PetClips.TailTwitch, 2),
        (PetClips.LickNose, 1),
        (PetClips.LookAtYou, 1),
    ];

    private readonly PetManifest _manifest;
    private readonly int _fps;
    private readonly PowerSettings _power;
    private readonly Func<double> _random;

    /// <summary>Was es nach dem Aufwachen vorhat; Stay heißt: bleiben, bis die Zeit in dieser Haltung um ist.</summary>
    private enum Purpose { Stay, GetUp, SleepOn }

    private readonly PetClip _sit;
    private readonly PetClip? _lookUp, _lookAtYou, _turnLeft, _turnRight;
    private readonly PetClip? _sitUp, _settleSide, _rollBack, _riseSide, _sitDown;
    private readonly IReadOnlyList<PetClip> _toSide, _outings, _lyingGames;
    /// <summary>Wege vom Sitzen auf den Bauch: tretelnd oder über das Aufstehen und eine Drehung im Kreis.</summary>
    private readonly List<IReadOnlyList<PetClip>> _waysDown = [];
    /// <summary>Strecken nach dem Aufwachen, vom Liegen bis zurück in den Sitz; leer, wenn eine Folge dafür fehlt.</summary>
    private readonly IReadOnlyList<PetClip> _stretch;
    /// <summary>Die Schleife je Haltung, die das Haustier einnehmen und auch wieder verlassen kann.</summary>
    private readonly Dictionary<string, PetClip> _loops = [];
    private readonly Dictionary<string, Bed> _beds = [];
    private readonly List<(PetClip Clip, int Weight)> _fidgets = [];
    /// <summary>Wie es sich in welcher Haltung streicheln lässt.</summary>
    private readonly Dictionary<string, Enjoyment> _enjoyments = [];

    /// <summary>Ein Schlafplatz. Enter führt aus der wachen Lage davor hinein.</summary>
    private sealed record Bed(PetClip Enter, PetClip? Startle, PetClip? Wake, PetClip? Ear);

    /// <summary>
    /// Ein Streicheln: Enjoy läuft, solange es dauert. Sitzend und wach liegend führen Begin und End hinein und hinaus,
    /// sonst beginnt und endet Enjoy schon in der Haltung.
    /// </summary>
    private sealed record Enjoyment(PetClip Enjoy, PetClip? Begin = null, PetClip? End = null);

    private PetClip _clip;
    private DateTimeOffset _clipStart;
    /// <summary>Was nach der laufenden Folge fest geplant ist, etwa Drehen und Hinlegen nach dem Aufstehen.</summary>
    private readonly Queue<PetClip> _planned = new();
    /// <summary>Zeitpunkt, zu dem das Bild nach dem Haltebild begonnen hat; null, solange noch nicht gehalten wurde.</summary>
    private DateTimeOffset? _resumedAt;
    private PetFrame? _fadeFrom;
    private string _pose = PetClips.Sit;
    private int _quietLoopsLeft;
    private Purpose _plan;
    /// <summary>Der zuletzt gewählte Schlafplatz; auf der Seite entscheidet er, ob es liegen bleibt oder weiter auf den Rücken rollt.</summary>
    private string? _bed;
    private bool _isRested;
    /// <summary>Wann es die Haltung von sich aus wechselt.</summary>
    private DateTimeOffset _changeAt;

    private DateTimeOffset _lastActivity;
    private DateTimeOffset _lastInput;
    private DateTimeOffset _toastUntil = DateTimeOffset.MinValue;
    private DateTimeOffset _gazeUntil = DateTimeOffset.MinValue;
    private DateTimeOffset? _startleAt;
    private DateTimeOffset _lastStartle = DateTimeOffset.MinValue;
    private bool _turnPending;
    /// <summary>Es wurde gestreichelt, kann es aber noch nicht zeigen, etwa weil es gerade spazieren geht.</summary>
    private bool _strokePending;
    private DateTimeOffset _strokeUntil = DateTimeOffset.MinValue;
    private Enjoyment? _enjoyment;

    private PetFrame? _shown;
    private DateTimeOffset _lastAdvance;

    public PetBrain(PetManifest manifest, PowerSettings power, Func<double> random, DateTimeOffset start)
    {
        _manifest = manifest;
        _fps = manifest.Fps;
        _power = power;
        _random = random;
        _lastActivity = start;
        _lastInput = start;
        _lastAdvance = start;

        _sit = Usable(PetClips.Sit, PetClips.Sit, PetClips.Sit)
            ?? throw new ArgumentException("Die Beschreibung hat keine Folge sit.", nameof(manifest));
        _lookUp = Usable(PetClips.LookUp, PetClips.Sit, PetClips.Sit);
        _lookAtYou = Usable(PetClips.LookAtYou, PetClips.Sit, PetClips.Sit);
        _turnLeft = Usable(PetClips.TurnLeft, PetClips.Sit, PetClips.Sit);
        _turnRight = Usable(PetClips.TurnRight, PetClips.Sit, PetClips.Sit);
        foreach (var (name, weight) in Fidgets)
        {
            if (Usable(name, PetClips.Sit, PetClips.Sit) is { } clip) _fidgets.Add((clip, weight));
        }

        _sitUp = Usable(PetClips.SitUp, PetClips.Lie, PetClips.Sit);
        _settleSide = Usable(PetClips.SettleSide, PetClips.SideUp, PetClips.Side);
        _rollBack = Usable(PetClips.RollBack, PetClips.SideUp, PetClips.Back);
        _riseSide = Usable(PetClips.RiseSide, PetClips.SideUp, PetClips.Lie);
        _toSide = Present(Usable(PetClips.RollOver, PetClips.Lie, PetClips.SideUp), Usable(PetClips.FlopOver, PetClips.Lie, PetClips.SideUp));
        _outings = Present(Usable(PetClips.Stroll, PetClips.Sit, PetClips.Sit), Usable(PetClips.Ball, PetClips.Sit, PetClips.Sit));
        _lyingGames = Present(Usable(PetClips.BallLie, PetClips.Lie, PetClips.Lie));

        _loops[PetClips.Sit] = _sit;
        var standUp = Usable(PetClips.StandUp, PetClips.Sit, PetClips.Stand);
        _sitDown = Usable(PetClips.SitDown, PetClips.Stand, PetClips.Sit);
        bool canStand = standUp is not null && _sitDown is not null && FindLoop(PetClips.Stand) is not null;
        if (canStand) _loops[PetClips.Stand] = FindLoop(PetClips.Stand)!;

        if (Usable(PetClips.LieDown, PetClips.Sit, PetClips.Lie) is { } lieDown) _waysDown.Add([lieDown]);
        if (canStand && Usable(PetClips.Lower, PetClips.Stand, PetClips.Lie) is { } lower)
            _waysDown.Add(Present(standUp, Usable(PetClips.Circle, PetClips.Stand, PetClips.Stand), lower));

        _stretch = Usable(PetClips.StretchLie, PetClips.Lie, PetClips.Lie) is { } stretchLie && _sitUp is not null ? [stretchLie, _sitUp] : [];
        var onAllFours = Present(Usable(PetClips.Arch, PetClips.Stand, PetClips.Stand), Usable(PetClips.Bow, PetClips.Stand, PetClips.Stand));
        if (canStand && _stretch.Count > 0 && onAllFours.Count > 0) _stretch = [.. _stretch, standUp!, .. onAllFours, _sitDown!];

        AddBeds();
        AddEnjoyments();
        _clip = _sit;
        _clipStart = start;
    }

    /// <summary>Die Folge, wenn es sie gibt und sie wirklich von der einen in die andere Haltung führt.</summary>
    private PetClip? Usable(string name, string from, string to) =>
        _manifest.Find(name) is { } clip && clip.Start == from && clip.End == to ? clip : null;

    private PetClip? FindLoop(string pose) => Usable(pose, pose, pose) is { Loop: true } loop ? loop : null;

    /// <summary>Trägt alle Schlafplätze ein, zu denen es einen Weg hin und wieder zurück bis in den Sitz gibt.</summary>
    private void AddBeds()
    {
        if (_waysDown.Count == 0 || _sitUp is null || FindLoop(PetClips.Lie) is not { } lie) return;
        _loops[PetClips.Lie] = lie;
        AddBed(PetClips.Sleep, PetClips.Lie, Usable(PetClips.FallAsleep, PetClips.Lie, PetClips.Sleep),
            PetClips.StartleLying, PetClips.Wake, PetClips.SleepEar);
        AddBed(PetClips.Loaf, PetClips.Lie, Usable(PetClips.TuckPaws, PetClips.Lie, PetClips.Loaf),
            PetClips.StartleLoaf, PetClips.UntuckPaws, PetClips.LoafEar);
        AddBed(PetClips.Curl, PetClips.Lie, Usable(PetClips.CurlUp, PetClips.Lie, PetClips.Curl),
            PetClips.StartleCurl, PetClips.Uncurl, PetClips.CurlEar);
        if (_toSide.Count == 0 || _riseSide is null || FindLoop(PetClips.SideUp) is not { } sideUp) return;
        _loops[PetClips.SideUp] = sideUp;
        AddBed(PetClips.Side, PetClips.SideUp, _settleSide, PetClips.StartleSide, PetClips.WakeSide, PetClips.SideEar);
        AddBed(PetClips.Back, PetClips.SideUp, _rollBack, PetClips.StartleBack, PetClips.WakeBack, PetClips.BackEar);
    }

    private void AddBed(string pose, string from, PetClip? enter, string startle, string wake, string ear)
    {
        if (enter is null || FindLoop(pose) is not { } loop) return;
        var bed = new Bed(enter, Usable(startle, pose, from), Usable(wake, pose, from), Usable(ear, pose, pose));
        if ((bed.Startle ?? bed.Wake) is null) return;
        _loops[pose] = loop;
        _beds[pose] = bed;
    }

    private void AddEnjoyments()
    {
        AddAwakeEnjoyment(PetClips.Sit, PetClips.StrokeBegin, PetClips.Stroked, PetClips.StrokeEnd);
        AddAwakeEnjoyment(PetClips.Lie, PetClips.StrokeBeginLie, PetClips.StrokedLie, PetClips.StrokeEndLie);
        AddQuietEnjoyment(PetClips.SideUp, PetClips.StrokeSideUp);
        AddQuietEnjoyment(PetClips.Sleep, PetClips.StrokeSleep);
        AddQuietEnjoyment(PetClips.Side, PetClips.StrokeSide);
        AddQuietEnjoyment(PetClips.Loaf, PetClips.StrokeLoaf);
        AddQuietEnjoyment(PetClips.Curl, PetClips.StrokeCurl);
        AddQuietEnjoyment(PetClips.Back, PetClips.StrokeBack);
    }

    private void AddAwakeEnjoyment(string pose, string begin, string enjoy, string end)
    {
        if (FindLoop(enjoy) is not { } loop || Usable(begin, pose, enjoy) is not { } enter || Usable(end, enjoy, pose) is not { } leave) return;
        _loops[enjoy] = loop;
        _enjoyments[pose] = new Enjoyment(loop, enter, leave);
    }

    private void AddQuietEnjoyment(string pose, string enjoy)
    {
        if (Usable(enjoy, pose, pose) is { } clip) _enjoyments[pose] = new Enjoyment(clip);
    }

    private bool IsAsleep => _beds.ContainsKey(_pose);

    /// <summary>Ob es Bilder dafür hat; ältere Bilderpakete haben keine.</summary>
    public bool CanBeStroked => _enjoyments.Count > 0;

    /// <summary>Schnurrt vom ersten Druck an, auch wenn es sich erst später streicheln lässt, bis es genug hatte.</summary>
    public bool IsPurring => _strokePending || (_enjoyment is { } enjoyment && (_clip == enjoyment.Begin || _clip == enjoyment.Enjoy));

    /// <summary>Übernimmt das Haustier in der Haltung, in der sein Auftritt beim Start geendet hat.</summary>
    public void TakeOver(string pose)
    {
        if (_loops.ContainsKey(pose)) _pose = pose;
    }

    /// <summary>Eine Eingabe am Controller oder an der Tastatur.</summary>
    public void Input(DateTimeOffset at)
    {
        _lastActivity = at;
        // Ist nichts zu sehen, gilt die Eingabe einem Spiel, einer anderen Seite oder weckt nur den Bildschirm.
        if (_shown is null) return;

        // Läuft schon die Frist nach dem Einschalten des Bildschirms, bleibt sie: Sonst schreckte es im Dunkeln auf.
        if (IsAsleep)
        {
            // Wer es streichelt, erschreckt es nicht mit dem nächsten Druck.
            if (!IsPurring) _startleAt = _startleAt is { } due && due > at ? due : at;
        }
        else
        {
            if (_plan == Purpose.SleepOn) _plan = Purpose.GetUp;
            if (at - _lastInput >= InputPause) _turnPending = true;
        }
        _lastInput = at;
    }

    /// <summary>Jemand streichelt es. Schläft es, schläft es weiter: Der Druck, der gerade als Eingabe kam, schreckt es nicht auf.</summary>
    public void Stroke(DateTimeOffset at)
    {
        if (!CanBeStroked) return;
        _startleAt = null;
        _turnPending = false;
        if (_changeAt < at + SleepAfterStroke) _changeAt = at + SleepAfterStroke;
        _strokeUntil = at + StrokeLength;
        if (!IsPurring) _strokePending = true;
    }

    /// <summary>Eine Meldung erscheint und ist <paramref name="visibleFor"/> lang zu sehen.</summary>
    public void ToastShown(DateTimeOffset at, TimeSpan visibleFor)
    {
        var until = at + visibleFor;
        if (until > _toastUntil) _toastUntil = until;
        // Eine Meldung weckt es sanft: Es wacht auf, sobald der laufende Atemzug zu Ende ist.
        if (_shown is null || !IsAsleep) return;
        if (_changeAt > at) _changeAt = at;
        _quietLoopsLeft = 1;
    }

    /// <summary>Das Bild für <paramref name="now"/>; null, wenn das Haustier nicht zu sehen ist.</summary>
    public PetPicture? Advance(DateTimeOffset now, PetSituation situation)
    {
        if (situation.IsScreenBlank)
        {
            // Auch von Hand ausgeschaltet kommt das Bild mit einem schlafenden Haustier zurück.
            if (!IsAsleep && PickBed()) _pose = _bed!;
            return Hide(now);
        }
        if (!situation.IsHomeShown || !situation.IsConsoleInFront) return Hide(now);

        bool restart = _shown is null || now < _lastAdvance || now - _lastAdvance > MaxStep;
        _lastAdvance = now;
        if (restart) Restart(now);
        else React(now);

        int number;
        double progress;
        while (!TryFrame(now, out number, out progress, out var end)) Continue(end);

        var frame = new PetFrame(_clip.Name, number);
        _shown = frame;
        // Auf dem Haltebild steht es still, sonst rückte es dort in jedem Takt vor und wieder zurück.
        var next = number == _clip.Hold ? null : _manifest.FindNext(frame);
        if (number > FadeFrames) _fadeFrom = null;
        var picture = _fadeFrom is { } under
            ? new PetPicture(frame, under, (number - 1 + progress) / FadeFrames)
            : new PetPicture(frame, null, 1);
        return next is null ? picture : picture with { Next = next, Progress = progress };
    }

    /// <summary>
    /// Die nächsten Bilder nach dem zuletzt gelieferten, wenn nichts dazwischenkommt: der Rest der laufenden Folge, was danach
    /// geplant ist und zuletzt die Schleife der Haltung, in der es endet. Daraus bestellt der Abspieler vor.
    /// </summary>
    public IReadOnlyList<PetFrame> Upcoming(int count)
    {
        var frames = new List<PetFrame>();
        if (_shown is not { } last) return frames;

        var clip = _clip;
        var planned = new Queue<PetClip>(_planned);
        int number = last.Number;
        while (frames.Count < count)
        {
            number++;
            if (number > clip.Frames)
            {
                clip = AfterEnjoying(clip, _lastAdvance + Offset(frames.Count))
                    ?? (planned.TryDequeue(out var next) ? next : LoopOf(clip.End));
                number = 1;
            }
            frames.Add(new PetFrame(clip.Name, number));
        }
        return frames;
    }

    private PetPicture? Hide(DateTimeOffset now)
    {
        // Spielen, Stöbern in anderen Seiten und ein dunkler Bildschirm sind keine Ruhe, nach der das Haustier einschläft.
        _lastActivity = now;
        _lastAdvance = now;
        _shown = null;
        _turnPending = false;
        _planned.Clear();
        StopEnjoying();
        return null;
    }

    /// <summary>Bricht das Streicheln ab; es sitzt oder liegt danach wieder wie zuvor.</summary>
    private void StopEnjoying()
    {
        if (_enjoyment?.End is { } end && _pose == end.Start) _pose = end.End;
        _enjoyment = null;
        _strokePending = false;
    }

    private void Restart(DateTimeOffset now)
    {
        _lastActivity = now;
        _turnPending = false;
        _planned.Clear();
        _fadeFrom = null;
        _startleAt = IsAsleep ? now + WakeDelay : null;
        Settle(now);
    }

    /// <summary>Anlässe, die die laufende Folge sofort unterbrechen.</summary>
    private void React(DateTimeOffset now)
    {
        if (_strokePending && IsInPlace && _enjoyments.TryGetValue(_clip.End, out var enjoyment))
        {
            _strokePending = false;
            _enjoyment = enjoyment;
            _strokeUntil = now + StrokeLength;
            Interrupt(enjoyment.Begin ?? enjoyment.Enjoy, now);
            return;
        }
        // Unterwegs passt der Anfang des Hochschauens nicht, denn das zeigt es sitzend auf seinem Platz.
        bool sitsThrough = _clip.Start == PetClips.Sit && _clip.End == PetClips.Sit && _clip.Shift is null;
        if (now < _toastUntil && _lookUp is not null && sitsThrough && _clip != _lookUp)
        {
            _turnPending = false;
            Interrupt(_lookUp, now);
            return;
        }
        // Erst wenn es liegt: Beim Einschlafen und beim Ablegen des Kopfs passt der Anfang des Aufschreckens nicht.
        if (_startleAt is { } due && now >= due && _clip.Start == _clip.End && _beds.TryGetValue(_clip.End, out var bed))
        {
            _startleAt = null;
            // Mal steht es danach auf, mal horcht es nur und schläft weiter.
            _plan = now - _lastStartle < StartleMemory || Random() < 0.5 ? Purpose.GetUp : Purpose.SleepOn;
            _lastStartle = now;
            Interrupt((bed.Startle ?? bed.Wake)!, now);
            return;
        }
        if (_turnPending)
        {
            _turnPending = false;
            // Läuft schon eine Bewegung, verfällt das Kopfdrehen: Zwei Bewegungen hintereinander wirken aufgezogen.
            if (_clip == _sit && PickTurn() is { } turn) Interrupt(turn, now);
        }
    }

    /// <summary>Es bleibt in seiner Haltung an seinem Platz und spielt nicht: Dann lässt sich jederzeit etwas anderes anfangen.</summary>
    private bool IsInPlace => _clip.Start == _clip.End && _clip.Shift is null && _clip.Ball is null;

    private PetClip? PickTurn()
    {
        if (_turnLeft is null || _turnRight is null) return _turnLeft ?? _turnRight;
        return Random() < 0.5 ? _turnLeft : _turnRight;
    }

    private void Interrupt(PetClip clip, DateTimeOffset now)
    {
        var from = _shown;
        _planned.Clear();
        Start(clip, now);
        _fadeFrom = from;
    }

    /// <summary>Die laufende Folge ist zu Ende: Was als Nächstes kommt, beginnt nahtlos bei <paramref name="at"/>.</summary>
    private void Continue(DateTimeOffset at)
    {
        if (AfterEnjoying(_clip, at) is { } enjoying)
        {
            Start(enjoying, at);
            return;
        }
        if (_planned.TryDequeue(out var planned))
        {
            Start(planned, at);
            return;
        }
        if (_clip.Start != _clip.End)
        {
            Settle(at);
            return;
        }
        bool isLoop = _clip == LoopOf(_pose);
        if (isLoop && --_quietLoopsLeft > 0)
        {
            Start(_clip, at);
            return;
        }
        var next = _pose switch
        {
            PetClips.Sit => AfterSitting(at, isLoop),
            PetClips.Lie => AfterLying(at),
            PetClips.Stand => _sitDown,
            PetClips.SideUp => _plan == Purpose.SleepOn || IsSleepy(at) ? EnterFromSide() : _riseSide,
            _ => AfterSleeping(at, isLoop),
        };
        if (next is null) Rest(at);
        else Start(next, at);
    }

    /// <summary>Was beim Streicheln auf eine seiner Folgen folgt; null, wenn sie nicht dazugehört oder es damit vorbei ist.</summary>
    private PetClip? AfterEnjoying(PetClip clip, DateTimeOffset at)
    {
        if (_enjoyment is not { } enjoyment) return null;
        if (clip == enjoyment.Begin) return enjoyment.Enjoy;
        if (clip != enjoyment.Enjoy) return null;
        return at < _strokeUntil ? enjoyment.Enjoy : enjoyment.End;
    }

    private PetClip? AfterSitting(DateTimeOffset at, bool isLoop)
    {
        if (at < _toastUntil && _lookUp is not null) return _lookUp;
        if (PickGame(_outings, MinSitting, MaxSitting, at) is { } outing) return outing;
        if (_loops.ContainsKey(PetClips.Lie) && (at >= _changeAt || (_beds.Count > 0 && IsSleepy(at)))) return Begin(Pick(_waysDown));
        if (!isLoop || PickFidget() is not { } fidget) return null;
        if (fidget == _lookAtYou)
            _gazeUntil = at + Offset((fidget.Hold ?? 1) - 1) + Between(MinGaze, MaxGaze);
        return fidget;
    }

    private PetClip? AfterLying(DateTimeOffset at)
    {
        if ((_plan == Purpose.SleepOn || (_plan == Purpose.Stay && IsSleepy(at))) && PickBed())
            return _bed is PetClips.Side or PetClips.Back ? Pick(_toSide) : _beds[_bed!].Enter;

        bool stretches = _isRested && _stretch.Count > 0 && Random() < StretchShare;
        _isRested = false;
        if (stretches) return Begin(_stretch);
        if (_plan == Purpose.Stay && PickGame(_lyingGames, MinLying, MaxLying, at) is { } game) return game;
        return _plan == Purpose.GetUp || at >= _changeAt ? _sitUp : null;
    }

    /// <summary>
    /// Ist die Zeit in dieser Haltung um, spielt es manchmal, statt die Haltung zu wechseln, und bleibt danach noch eine Weile.
    /// </summary>
    private PetClip? PickGame(IReadOnlyList<PetClip> games, TimeSpan min, TimeSpan max, DateTimeOffset at)
    {
        if (games.Count == 0 || at < _changeAt || IsSleepy(at + OutingLead) || Random() >= OutingShare) return null;
        var game = Pick(games);
        _changeAt = at + Offset(game.Frames) + Between(min, max);
        return game;
    }

    /// <summary>Beginnt mehrere Folgen, die nacheinander ablaufen.</summary>
    private PetClip Begin(IReadOnlyList<PetClip> way)
    {
        foreach (var clip in way.Skip(1)) _planned.Enqueue(clip);
        return way[0];
    }

    /// <summary>Von der Seite in den gewählten Schlaf: Liegt sein Platz auf dem Rücken, rollt es weiter.</summary>
    private PetClip? EnterFromSide()
    {
        string bed = _bed is PetClips.Side or PetClips.Back ? _bed : PetClips.Side;
        return _beds.GetValueOrDefault(bed)?.Enter ?? _riseSide;
    }

    private PetClip? AfterSleeping(DateTimeOffset at, bool isLoop)
    {
        var bed = _beds[_pose];
        if (at >= _changeAt)
        {
            // Ausgeschlafen: Sonst legte es sich gleich wieder hin, weil noch immer niemand etwas gedrückt hat.
            _lastActivity = at;
            _plan = Purpose.GetUp;
            _isRested = true;
            return bed.Wake ?? bed.Startle;
        }
        return isLoop ? bed.Ear : null;
    }

    /// <summary>Kommt in der Haltung an, in der die letzte Folge endet, und bleibt dort eine Weile.</summary>
    private void Settle(DateTimeOffset at)
    {
        if (IsAsleep || _pose == PetClips.Sit) _plan = Purpose.Stay;
        _changeAt = at + _pose switch
        {
            PetClips.Sit => Between(MinSitting, MaxSitting),
            _ when IsAsleep => Between(MinNap, MaxNap),
            _ => Between(MinLying, MaxLying),
        };
        Rest(at);
    }

    /// <summary>Beginnt die Schleife der Haltung und würfelt, wie viele Durchläufe bis zur nächsten Bewegung vergehen.</summary>
    private void Rest(DateTimeOffset at)
    {
        Start(LoopOf(_pose), at);
        _quietLoopsLeft = MinQuietLoops + (int)(Random() * (MaxQuietLoops - MinQuietLoops + 1));
    }

    /// <summary>Wählt, wo es als Nächstes schläft: alle Plätze gleich oft. Gibt false zurück, wenn es nirgends schlafen kann.</summary>
    private bool PickBed()
    {
        if (_beds.Count == 0) return false;
        _bed = Pick(_beds.Keys.ToList());
        return true;
    }

    private T Pick<T>(IReadOnlyList<T> options) => options[(int)(Random() * options.Count)];

    private static IReadOnlyList<PetClip> Present(params PetClip?[] clips) => clips.OfType<PetClip>().ToList();

    private PetClip? PickFidget()
    {
        if (_fidgets.Count == 0) return null;
        double pick = Random() * _fidgets.Sum(fidget => fidget.Weight);
        foreach (var (clip, weight) in _fidgets)
        {
            if (pick < weight) return clip;
            pick -= weight;
        }
        return _fidgets[^1].Clip;
    }

    private void Start(PetClip clip, DateTimeOffset at)
    {
        _clip = clip;
        _clipStart = at;
        _resumedAt = null;
        _fadeFrom = null;
        // Die Haltung gilt schon beim Beginn: Wird die Folge abgebrochen, geht es in der Haltung weiter, auf die sie zuläuft.
        _pose = clip.End;
    }

    /// <summary>
    /// Nummer des Bilds, das zu <paramref name="now"/> zu sehen ist. Gibt false zurück, wenn die Folge
    /// schon zu Ende ist; <paramref name="end"/> ist dann ihr exakter Endzeitpunkt. <paramref name="progress"/> sagt,
    /// welcher Teil der Zeit dieses Bilds schon um ist.
    /// </summary>
    private bool TryFrame(DateTimeOffset now, out int number, out double progress, out DateTimeOffset end)
    {
        progress = 0;
        int hold = _clip.Hold ?? 0;
        if (_resumedAt is null)
        {
            number = FrameAt(now - _clipStart);
            if (hold > 0 && number > hold)
            {
                var occasionEnd = OccasionEnd();
                if (now < occasionEnd)
                {
                    number = hold;
                    end = default;
                    return true;
                }
                // Das Bild nach dem Haltebild beginnt genau dann, wenn der Anlass endet.
                var natural = _clipStart + Offset(hold);
                _resumedAt = occasionEnd > natural ? occasionEnd : natural;
            }
        }
        if (_resumedAt is { } resumed)
        {
            number = hold + FrameAt(now - resumed);
            progress = ProgressAt(now - resumed);
            end = resumed + Offset(_clip.Frames - hold);
        }
        else
        {
            number = FrameAt(now - _clipStart);
            progress = ProgressAt(now - _clipStart);
            end = _clipStart + Offset(_clip.Frames);
        }
        return number <= _clip.Frames;
    }

    /// <summary>Bis wann der Anlass andauert, der die laufende Folge auf ihrem Haltebild stehen lässt.</summary>
    private DateTimeOffset OccasionEnd()
    {
        if (_clip == _lookUp) return _toastUntil;
        if (_clip == _lookAtYou) return _gazeUntil;
        return DateTimeOffset.MinValue;
    }

    private PetClip LoopOf(string pose) => _loops.GetValueOrDefault(pose, _sit);

    private bool IsSleepy(DateTimeOffset at) => at - _lastActivity >= SleepAfter();

    private TimeSpan SleepAfter()
    {
        int minutes = _power.IdleMinutes;
        if (minutes <= 0) return SleepWithoutBlanking;
        var blank = TimeSpan.FromMinutes(minutes);
        var half = blank / 2;
        return blank - SleepLead > half ? blank - SleepLead : half;
    }

    private TimeSpan Between(TimeSpan min, TimeSpan max) => min + (max - min) * Random();

    // Gerechnet wird in ganzen Ticks: Bild n+1 beginnt ceil(n · Sekunde / Bildrate) Ticks nach dem ersten.
    // Mit Gleitkommazahlen landete ein Aufruf genau auf einer Bildgrenze mal davor, mal dahinter.
    private TimeSpan Offset(int frames) =>
        TimeSpan.FromTicks((frames * TimeSpan.TicksPerSecond + _fps - 1) / _fps);

    private int FrameAt(TimeSpan sinceStart) =>
        (int)Math.Min(int.MaxValue - 1, Math.Max(0, sinceStart.Ticks) * _fps / TimeSpan.TicksPerSecond) + 1;

    private double ProgressAt(TimeSpan sinceStart) =>
        Math.Max(0, sinceStart.Ticks) * _fps % TimeSpan.TicksPerSecond / (double)TimeSpan.TicksPerSecond;

    private double Random() => Math.Clamp(_random(), 0, 0.999999);
}
