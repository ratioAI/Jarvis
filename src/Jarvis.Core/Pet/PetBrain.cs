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
    /// <summary>So lange bleibt es stehen, wenn es nur aufgestanden ist, um sich umzusehen.</summary>
    public static readonly TimeSpan MinStanding = TimeSpan.FromSeconds(15);
    public static readonly TimeSpan MaxStanding = TimeSpan.FromSeconds(40);
    /// <summary>So lange schaut es nicht noch einmal traurig nach unten; öfter sähe es krank aus.</summary>
    public static readonly TimeSpan SadPause = TimeSpan.FromMinutes(5);
    /// <summary>So lange nach Streicheln, Spielen, einem Schreck oder einer Meldung schaut es nicht traurig: Es sähe nach einer Antwort darauf aus.</summary>
    public static readonly TimeSpan CheerfulFor = TimeSpan.FromMinutes(1);
    /// <summary>So lange schläft es, bis es von selbst aufwacht.</summary>
    public static readonly TimeSpan MinNap = TimeSpan.FromMinutes(4);
    public static readonly TimeSpan MaxNap = TimeSpan.FromMinutes(12);
    /// <summary>Wer es so kurz nach dem letzten Aufschrecken noch einmal weckt, bekommt es wach.</summary>
    public static readonly TimeSpan StartleMemory = TimeSpan.FromMinutes(1);
    /// <summary>Liegt zwischen zwei Aufrufen mehr, hing die Oberfläche oder die Uhr wurde gestellt: Die Schleife beginnt neu.</summary>
    public static readonly TimeSpan MaxStep = TimeSpan.FromSeconds(1);
    /// <summary>So oft geht es spazieren oder spielt mit dem Ball, wenn es nach einer Weile etwas anderes tun will.</summary>
    public const double OutingShare = 0.35;
    /// <summary>So oft steht es auf, um sich eine Weile umzusehen, wenn es weder spazieren geht noch spielt.</summary>
    public const double StandShare = 0.35;
    /// <summary>So oft streckt es sich, nachdem es von selbst aufgewacht ist.</summary>
    public const double StretchShare = 0.5;
    /// <summary>Wird es innerhalb dieser Zeit müde, bricht es zu keinem Ausflug mehr auf; der längste dauert gut 22 Sekunden.</summary>
    public static readonly TimeSpan OutingLead = TimeSpan.FromSeconds(30);
    /// <summary>So lange wirkt ein Druck nach: Kam an einer Stelle, an der es aufhören kann, so lange keiner mehr, hört es auf.</summary>
    public static readonly TimeSpan StrokeLength = TimeSpan.FromSeconds(1.5);
    /// <summary>So lange schnurrt es, wenn es sich gerade nicht streicheln lässt, etwa unterwegs: einmal aus- und eingeatmet.</summary>
    public static readonly TimeSpan PurrLength = TimeSpan.FromSeconds(3);
    /// <summary>So lange schläft es nach dem Streicheln noch weiter, damit es nicht davon aufzuwachen scheint.</summary>
    public static readonly TimeSpan SleepAfterStroke = TimeSpan.FromMinutes(1);
    /// <summary>Über so viele Bilder blendet eine Reaktion in die laufende Folge ein (250 ms bei 12 Bildern je Sekunde).</summary>
    public const int FadeFrames = 3;
    public const int MinQuietLoops = 1;
    public const int MaxQuietLoops = 2;

    /// <summary>Kleine Bewegungen und Blicke, die das Haustier in einer Haltung von sich aus macht, mit ihrer Häufigkeit.</summary>
    private static readonly (string Pose, string Name, int Weight)[] Fidgets =
    [
        (PetClips.Sit, PetClips.Blink, 6),
        (PetClips.Sit, PetClips.SlowBlink, 3),
        (PetClips.Sit, PetClips.TailTwitch, 1),
        (PetClips.Sit, PetClips.LickNose, 2),
        (PetClips.Sit, PetClips.LookAtYou, 2),
        (PetClips.Sit, PetClips.GazeLeft, 4),
        (PetClips.Sit, PetClips.GazeRight, 4),
        (PetClips.Sit, PetClips.Listen, 4),
        (PetClips.Sit, PetClips.GazeDown, 1),
        (PetClips.Lie, PetClips.GazeLeftLie, 4),
        (PetClips.Lie, PetClips.GazeRightLie, 3),
        (PetClips.Lie, PetClips.ListenLie, 4),
        (PetClips.Lie, PetClips.GazeDownLie, 1),
        (PetClips.SideUp, PetClips.GazeSideUp, 1),
        (PetClips.Stand, PetClips.GazeLeftStand, 4),
        (PetClips.Stand, PetClips.GazeRightStand, 4),
        (PetClips.Stand, PetClips.GazeDownStand, 1),
    ];
    private static readonly string[] SadGazes = [PetClips.GazeDown, PetClips.GazeDownLie, PetClips.GazeDownStand];

    private readonly PetManifest _manifest;
    private readonly int _fps;
    private readonly PowerSettings _power;
    private readonly Func<double> _random;

    /// <summary>Was es nach dem Aufwachen vorhat; Stay heißt: bleiben, bis die Zeit in dieser Haltung um ist.</summary>
    private enum Purpose { Stay, GetUp, SleepOn }

    private readonly PetClip _sit;
    private readonly PetClip? _lookAtYou;
    private readonly PetClip? _sitUp, _settleSide, _rollBack, _riseSide, _standUp, _sitDown;
    /// <summary>Wie es zu einer Meldung hochschaut, je Haltung.</summary>
    private readonly Dictionary<string, PetClip> _lookUps = [];
    /// <summary>
    /// Was läuft, solange eine Folge auf ihrem Haltebild wartet: Es atmet und bewegt die Ohren. Fehlt die Schleife, steht das Bild.
    /// </summary>
    private readonly Dictionary<PetClip, PetClip> _holdLoops = [];
    /// <summary>Wohin es den Kopf dreht, wenn jemand nach langer Pause etwas drückt, je Haltung.</summary>
    private readonly Dictionary<string, IReadOnlyList<PetClip>> _turns = [];
    private readonly IReadOnlyList<PetClip> _toSide, _outings, _lyingGames;
    /// <summary>Wege vom Sitzen auf den Bauch: tretelnd oder über das Aufstehen und eine Drehung im Kreis.</summary>
    private readonly List<IReadOnlyList<PetClip>> _waysDown = [];
    /// <summary>Strecken nach dem Aufwachen, vom Liegen bis zurück in den Sitz; leer, wenn eine Folge dafür fehlt.</summary>
    private readonly IReadOnlyList<PetClip> _stretch;
    /// <summary>Die Schleife je Haltung, die das Haustier einnehmen und auch wieder verlassen kann.</summary>
    private readonly Dictionary<string, PetClip> _loops = [];
    private readonly Dictionary<string, Bed> _beds = [];
    private readonly Dictionary<string, List<(PetClip Clip, int Weight)>> _fidgets = [];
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
    /// <summary>Die Folge, die gerade auf ihrem Haltebild wartet, während statt des Bilds ihre Schleife läuft.</summary>
    private PetClip? _held;
    /// <summary>Zeitpunkt, zu dem das Bild nach dem Haltebild begonnen hat; null, solange noch nicht gehalten wurde.</summary>
    private DateTimeOffset? _resumedAt;
    /// <summary>Bis zu diesem Bild läuft die Folge, bevor sich entscheidet, wie es weitergeht; meist ist es ihr letztes.</summary>
    private int _stopAfter;
    private PetFrame? _fadeFrom;
    /// <summary>Das Bild, mit dem die Überblendung beginnt.</summary>
    private int _fadeStart;
    private string _pose = PetClips.Sit;
    private int _quietLoopsLeft;
    private PetClip? _lastFidget;
    private DateTimeOffset _sadAgainAt = DateTimeOffset.MinValue;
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
    /// <summary>Es wurde gestreichelt, kann es aber noch nicht zeigen, etwa weil es gerade spazieren geht. Danach ist es vergessen.</summary>
    private DateTimeOffset? _strokePendingUntil;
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
        _lookAtYou = Usable(PetClips.LookAtYou, PetClips.Sit, PetClips.Sit);
        AddReactions(PetClips.Sit, PetClips.LookUp, PetClips.TurnLeft, PetClips.TurnRight);
        AddReactions(PetClips.Stand, PetClips.LookUpStand, PetClips.GazeLeftStand, PetClips.GazeRightStand);
        AddHoldLoop(_lookUps.GetValueOrDefault(PetClips.Sit), PetClips.LookingUp);
        AddHoldLoop(_lookUps.GetValueOrDefault(PetClips.Stand), PetClips.LookingUpStand);
        AddHoldLoop(_lookAtYou, PetClips.LookingAtYou);
        foreach (var (pose, name, weight) in Fidgets)
        {
            if (Usable(name, pose, pose) is not { } clip) continue;
            if (!_fidgets.TryGetValue(pose, out var ofPose)) _fidgets[pose] = ofPose = [];
            ofPose.Add((clip, weight));
        }

        _sitUp = Usable(PetClips.SitUp, PetClips.Lie, PetClips.Sit);
        _settleSide = Usable(PetClips.SettleSide, PetClips.SideUp, PetClips.Side);
        _rollBack = Usable(PetClips.RollBack, PetClips.SideUp, PetClips.Back);
        _riseSide = Usable(PetClips.RiseSide, PetClips.SideUp, PetClips.Lie);
        _toSide = Present(Usable(PetClips.RollOver, PetClips.Lie, PetClips.SideUp), Usable(PetClips.FlopOver, PetClips.Lie, PetClips.SideUp));
        _outings = Present(Usable(PetClips.Stroll, PetClips.Sit, PetClips.Sit), Usable(PetClips.Ball, PetClips.Sit, PetClips.Sit));
        _lyingGames = Present(Usable(PetClips.BallLie, PetClips.Lie, PetClips.Lie));

        _loops[PetClips.Sit] = _sit;
        _standUp = Usable(PetClips.StandUp, PetClips.Sit, PetClips.Stand);
        _sitDown = Usable(PetClips.SitDown, PetClips.Stand, PetClips.Sit);
        bool canStand = _standUp is not null && _sitDown is not null && FindLoop(PetClips.Stand) is not null;
        if (canStand) _loops[PetClips.Stand] = FindLoop(PetClips.Stand)!;

        if (Usable(PetClips.LieDown, PetClips.Sit, PetClips.Lie) is { } lieDown) _waysDown.Add([lieDown]);
        if (canStand && Usable(PetClips.Lower, PetClips.Stand, PetClips.Lie) is { } lower)
            _waysDown.Add(Present(_standUp, Usable(PetClips.Circle, PetClips.Stand, PetClips.Stand), lower));

        _stretch = Usable(PetClips.StretchLie, PetClips.Lie, PetClips.Lie) is { } stretchLie && _sitUp is not null ? [stretchLie, _sitUp] : [];
        var onAllFours = Present(Usable(PetClips.Arch, PetClips.Stand, PetClips.Stand), Usable(PetClips.Bow, PetClips.Stand, PetClips.Stand));
        if (canStand && _stretch.Count > 0 && onAllFours.Count > 0) _stretch = [.. _stretch, _standUp!, .. onAllFours, _sitDown!];

        AddBeds();
        AddEnjoyments();
        _clip = _sit;
        _clipStart = start;
        _stopAfter = _sit.Frames;
    }

    /// <summary>Die Folge, wenn es sie gibt und sie wirklich von der einen in die andere Haltung führt.</summary>
    private PetClip? Usable(string name, string from, string to) =>
        _manifest.Find(name) is { } clip && clip.Start == from && clip.End == to ? clip : null;

    private PetClip? FindLoop(string pose) => Usable(pose, pose, pose) is { Loop: true } loop ? loop : null;

    private void AddHoldLoop(PetClip? clip, string loop)
    {
        if (clip is { Hold: not null } && FindLoop(loop) is { } alive) _holdLoops[clip] = alive;
    }

    private void AddReactions(string pose, string lookUp, string turnLeft, string turnRight)
    {
        if (Usable(lookUp, pose, pose) is { } up) _lookUps[pose] = up;
        _turns[pose] = Present(Usable(turnLeft, pose, pose), Usable(turnRight, pose, pose));
    }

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
        AddAwakeEnjoyment(PetClips.Stand, PetClips.StrokeBeginStand, PetClips.StrokedStand, PetClips.StrokeEndStand);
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

    /// <summary>Schnurrt vom ersten Druck an, auch wenn es sich gerade nicht streicheln lässt.</summary>
    public bool IsPurring => _strokePendingUntil is not null || IsEnjoying;

    private bool IsEnjoying => _enjoyment is { } enjoyment && (_clip == enjoyment.Begin || _clip == enjoyment.Enjoy);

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
        CheerUp(at);
        if (!IsEnjoying) _strokePendingUntil = at + PurrLength;
    }

    /// <summary>Eine Meldung erscheint und ist <paramref name="visibleFor"/> lang zu sehen.</summary>
    public void ToastShown(DateTimeOffset at, TimeSpan visibleFor)
    {
        var until = at + visibleFor;
        if (until > _toastUntil) _toastUntil = until;
        CheerUp(until);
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
        // Auf dem Haltebild steht es still, sonst rückte es dort in jedem Takt vor und wieder zurück. Seine Schleife beginnt mit ihm.
        var next = number == _clip.Hold ? null : _manifest.FindNext(frame);
        int faded = number - _fadeStart;
        if (faded >= FadeFrames) _fadeFrom = null;
        var picture = _fadeFrom is { } under
            ? new PetPicture(frame, under, (faded + progress) / FadeFrames)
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
        int number = last.Number, stopAfter = _stopAfter;
        var held = _held;
        while (frames.Count < count)
        {
            number++;
            var at = _lastAdvance + Offset(frames.Count);
            if (held is not null && at >= OccasionEnd(held))
            {
                (clip, number, stopAfter) = (held, held.Hold!.Value + 1, held.Frames);
                held = null;
            }
            else if (number > stopAfter && held is not null) number = 1;
            else if (number > stopAfter && WaitsAt(clip, stopAfter) && at < OccasionEnd(clip))
            {
                held = clip;
                clip = _holdLoops[clip];
                (number, stopAfter) = (1, clip.Frames);
            }
            else if (number > stopAfter && WaitsAt(clip, stopAfter)) stopAfter = clip.Frames;
            else if (number > stopAfter && GoesOnHalfway(clip, stopAfter, at)) stopAfter = clip.Frames;
            else if (number > stopAfter)
            {
                clip = AfterEnjoying(clip, at) ?? (planned.TryDequeue(out var next) ? next : LoopOf(clip.End));
                number = 1;
                stopAfter = FirstStopOf(clip);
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
        _strokePendingUntil = null;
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
        if (_held is { } held && now >= OccasionEnd(held)) StopHolding(held);
        if (now >= _strokePendingUntil) _strokePendingUntil = null;
        if (_strokePendingUntil is not null && BeginEnjoying(now)) return;
        // Unterwegs passt der Anfang des Hochschauens nicht, denn das zeigt es auf seinem Platz.
        if (now < _toastUntil && IsInPlace && _lookUps.TryGetValue(_pose, out var lookUp) && (_held ?? _clip) != lookUp)
        {
            _turnPending = false;
            Interrupt(lookUp, now);
            return;
        }
        // Erst wenn es liegt: Beim Einschlafen und beim Ablegen des Kopfs passt der Anfang des Aufschreckens nicht.
        if (_startleAt is { } due && now >= due && _clip.Start == _clip.End && _beds.TryGetValue(_clip.End, out var bed))
        {
            _startleAt = null;
            // Mal steht es danach auf, mal horcht es nur und schläft weiter.
            _plan = now - _lastStartle < StartleMemory || Random() < 0.5 ? Purpose.GetUp : Purpose.SleepOn;
            _lastStartle = now;
            CheerUp(now);
            Interrupt((bed.Startle ?? bed.Wake)!, now);
            return;
        }
        if (_turnPending)
        {
            _turnPending = false;
            // Läuft schon eine Bewegung, verfällt das Kopfdrehen: Zwei Bewegungen hintereinander wirken aufgezogen.
            if (_clip == LoopOf(_pose) && _turns.TryGetValue(_pose, out var turns) && turns.Count > 0) Interrupt(Pick(turns), now);
        }
    }

    /// <summary>Lässt sich streicheln, wenn es gerade kann; sonst false.</summary>
    private bool BeginEnjoying(DateTimeOffset now)
    {
        PetClip begin;
        int first = 1;
        if (_enjoyment is { Begin: { } raise, End: { } sink } && _clip == sink)
        {
            // Der Kopf sinkt so schnell, wie er sich hebt: Von dort, wo er gerade ist, kommt er wieder hoch.
            begin = raise;
            first = Math.Max(1, raise.Frames + 1 - _shown!.Value.Number);
        }
        else if (IsInPlace && _enjoyments.TryGetValue(_pose, out var enjoyment))
        {
            _enjoyment = enjoyment;
            begin = enjoyment.Begin ?? enjoyment.Enjoy;
        }
        else return false;

        _strokePendingUntil = null;
        _strokeUntil = now + StrokeLength;
        Interrupt(begin, now, first);
        return true;
    }

    /// <summary>Es bleibt in seiner Haltung an seinem Platz und spielt nicht: Dann lässt sich jederzeit etwas anderes anfangen.</summary>
    private bool IsInPlace => _clip.Start == _clip.End && _clip.Ball is null && (_clip.Shift is not { } shift || shift.All(x => x == shift[0]));

    private void Interrupt(PetClip clip, DateTimeOffset now, int first = 1)
    {
        var from = _shown;
        _planned.Clear();
        Start(clip, now - Offset(first - 1));
        _fadeFrom = from;
        _fadeStart = first;
    }

    /// <summary>Die laufende Folge ist zu Ende: Was als Nächstes kommt, beginnt nahtlos bei <paramref name="at"/>.</summary>
    private void Continue(DateTimeOffset at)
    {
        if (GoesOnHolding(at)) return;
        if (GoesOnHalfway(_clip, _stopAfter, at))
        {
            _stopAfter = _clip.Frames;
            return;
        }
        if (AfterEnjoying(_clip, at) is { } enjoying)
        {
            if (_stopAfter < _clip.Frames) Interrupt(enjoying, at);
            else Start(enjoying, at);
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
            PetClips.Lie => AfterLying(at, isLoop),
            PetClips.Stand => AfterStanding(at, isLoop),
            PetClips.SideUp => AfterLyingOnItsSide(at, isLoop),
            _ => AfterSleeping(at, isLoop),
        };
        if (next is null) Rest(at);
        else Start(next, at);
    }

    /// <summary>Beginnt oder wiederholt die Schleife statt des Haltebilds, oder lässt die Folge weiterlaufen, wenn der Anlass vorbei ist.</summary>
    private bool GoesOnHolding(DateTimeOffset at)
    {
        var waiting = _held ?? (WaitsAt(_clip, _stopAfter) ? _clip : null);
        if (waiting is null) return false;
        if (at >= OccasionEnd(waiting))
        {
            if (_held is null) _stopAfter = _clip.Frames;
            else StopHolding(waiting);
            return true;
        }
        Start(_holdLoops[waiting], at);
        _held = waiting;
        _pose = waiting.End;
        return true;
    }

    private bool WaitsAt(PetClip clip, int stopAfter) => stopAfter == clip.Hold && _holdLoops.ContainsKey(clip);

    /// <summary>Der Anlass ist vorbei: Von dort, wo die Schleife gerade ist, geht es mit dem Bild nach dem Haltebild weiter.</summary>
    private void StopHolding(PetClip held)
    {
        Interrupt(held, OccasionEnd(held), held.Hold!.Value + 1);
        _stopAfter = held.Frames;
    }

    /// <summary>
    /// Beim Streicheln reibt es den Kopf erst zur einen, dann zur anderen Seite. In der Mitte der Schleife steht er gerade,
    /// deshalb kann es schon dort aufhören.
    /// </summary>
    private int FirstStopOf(PetClip clip)
    {
        if (_holdLoops.ContainsKey(clip)) return clip.Hold!.Value;
        return _enjoyment is { End: not null } enjoyment && clip == enjoyment.Enjoy ? clip.Frames / 2 : clip.Frames;
    }

    private bool GoesOnHalfway(PetClip clip, int stopAfter, DateTimeOffset at) => stopAfter < clip.Frames && at < _strokeUntil;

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
        if (at < _toastUntil && _lookUps.GetValueOrDefault(PetClips.Sit) is { } lookUp) return lookUp;
        if (PickGame(_outings, MinSitting, MaxSitting, at) is { } outing) return outing;
        if (_loops.ContainsKey(PetClips.Stand) && at >= _changeAt && !IsSleepy(at + OutingLead) && Random() < StandShare) return _standUp;
        if (_loops.ContainsKey(PetClips.Lie) && (at >= _changeAt || (_beds.Count > 0 && IsSleepy(at)))) return Begin(Pick(_waysDown));
        if (!isLoop || PickFidget(at) is not { } fidget) return null;
        if (fidget == _lookAtYou)
            _gazeUntil = at + Offset((fidget.Hold ?? 1) - 1) + Between(MinGaze, MaxGaze);
        return fidget;
    }

    private PetClip? AfterStanding(DateTimeOffset at, bool isLoop)
    {
        if (at < _toastUntil && _lookUps.GetValueOrDefault(PetClips.Stand) is { } lookUp) return lookUp;
        if (at >= _changeAt || IsSleepy(at)) return _sitDown;
        return isLoop ? PickFidget(at) : null;
    }

    private PetClip? AfterLyingOnItsSide(DateTimeOffset at, bool isLoop)
    {
        // Es schaut sich höchstens einmal um, dann schläft es weiter oder steht auf.
        if (isLoop && _lastFidget?.End != PetClips.SideUp && PickFidget(at) is { } fidget) return fidget;
        return _plan == Purpose.SleepOn || IsSleepy(at) ? EnterFromSide() : _riseSide;
    }

    private PetClip? AfterLying(DateTimeOffset at, bool isLoop)
    {
        if ((_plan == Purpose.SleepOn || (_plan == Purpose.Stay && IsSleepy(at))) && PickBed())
            return _bed is PetClips.Side or PetClips.Back ? Pick(_toSide) : _beds[_bed!].Enter;

        bool stretches = _isRested && _stretch.Count > 0 && Random() < StretchShare;
        _isRested = false;
        if (stretches) return Begin(_stretch);
        if (_plan == Purpose.Stay && PickGame(_lyingGames, MinLying, MaxLying, at) is { } game) return game;
        if (_plan == Purpose.GetUp || at >= _changeAt) return _sitUp;
        return isLoop ? PickFidget(at) : null;
    }

    /// <summary>
    /// Ist die Zeit in dieser Haltung um, spielt es manchmal, statt die Haltung zu wechseln, und bleibt danach noch eine Weile.
    /// </summary>
    private PetClip? PickGame(IReadOnlyList<PetClip> games, TimeSpan min, TimeSpan max, DateTimeOffset at)
    {
        if (games.Count == 0 || at < _changeAt || IsSleepy(at + OutingLead) || Random() >= OutingShare) return null;
        var game = Pick(games);
        _changeAt = at + Offset(game.Frames) + Between(min, max);
        CheerUp(at + Offset(game.Frames));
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
            PetClips.Stand => Between(MinStanding, MaxStanding),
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

    /// <summary>Wählt eine kleine Bewegung für die Haltung, nach Möglichkeit nicht dieselbe wie eben.</summary>
    private PetClip? PickFidget(DateTimeOffset at)
    {
        if (!_fidgets.TryGetValue(_pose, out var options)) return null;
        if (at < _sadAgainAt) options = options.Where(option => !SadGazes.Contains(option.Clip.Name)).ToList();
        if (options.Count > 1) options = options.Where(option => option.Clip != _lastFidget).ToList();
        if (options.Count == 0) return null;

        _lastFidget = options[^1].Clip;
        double pick = Random() * options.Sum(option => option.Weight);
        foreach (var (clip, weight) in options)
        {
            if (pick < weight)
            {
                _lastFidget = clip;
                break;
            }
            pick -= weight;
        }
        if (SadGazes.Contains(_lastFidget.Name)) _sadAgainAt = at + SadPause;
        return _lastFidget;
    }

    private void CheerUp(DateTimeOffset at)
    {
        if (_sadAgainAt < at + CheerfulFor) _sadAgainAt = at + CheerfulFor;
    }

    private void Start(PetClip clip, DateTimeOffset at)
    {
        _clip = clip;
        _clipStart = at;
        _stopAfter = FirstStopOf(clip);
        _held = null;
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
        int hold = _holdLoops.ContainsKey(_clip) ? 0 : _clip.Hold ?? 0;
        if (_resumedAt is null)
        {
            number = FrameAt(now - _clipStart);
            if (hold > 0 && number > hold)
            {
                var occasionEnd = OccasionEnd(_clip);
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
            end = _clipStart + Offset(_stopAfter);
        }
        return number <= _stopAfter;
    }

    /// <summary>Bis wann der Anlass andauert, der eine Folge auf ihrem Haltebild warten lässt.</summary>
    private DateTimeOffset OccasionEnd(PetClip clip)
    {
        if (_lookUps.ContainsValue(clip)) return _toastUntil;
        if (clip == _lookAtYou) return _gazeUntil;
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
