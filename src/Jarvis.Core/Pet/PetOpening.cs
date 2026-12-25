using Jarvis.Core.Intro;

namespace Jarvis.Core.Pet;

/// <summary>
/// Der Auftritt des Haustiers beim Start: Es schläft eingerollt, bis die Lichter es wecken, steht auf, schaut sich um und dem
/// Zuschauer in die Augen und legt sich wieder hin, sobald die Musik leiser wird. Danach übernimmt <see cref="PetBrain"/>.
/// </summary>
public sealed class PetOpening
{
    /// <summary>Beim Aufschrecken horcht es eine Weile reglos; hier fällt das weg, damit es mit dem Lied zusammen aufsteht.</summary>
    private const int LastFrameBeforeListening = 5;
    private const int FirstFrameAfterListening = 21;
    private static readonly TimeSpan GazeLength = TimeSpan.FromSeconds(1);
    private static readonly string[] WakingClips = [PetClips.Curl, PetClips.StartleCurl, PetClips.SitUp];
    private static readonly string[] StandingClips = [PetClips.StandUp, PetClips.Stand, PetClips.Circle, PetClips.Lower];

    private readonly PetManifest _manifest;
    private readonly int _fps;
    private readonly double _wake;
    private readonly double _landing;
    private readonly PetClip _asleep;
    /// <summary>Alle Bilder ab dem Aufwachen; leer, wenn eine der Folgen dafür fehlt.</summary>
    private readonly List<PetFrame> _frames = [];
    /// <summary>Stellen in <see cref="_frames"/>, an denen das Bild nicht an das vorige anschließt.</summary>
    private readonly List<int> _cuts = [];

    public PetOpening(PetManifest manifest, IntroScore score)
    {
        _manifest = manifest;
        _fps = manifest.Fps;
        _wake = score.Ignition;
        _landing = score.Landing;
        var sit = manifest.Find(PetClips.Sit) ?? throw new ArgumentException("Ohne sitzende Folge gibt es kein Haustier.", nameof(manifest));
        _asleep = sit;
        if (manifest.Find(PetClips.Curl) is not { } curl || manifest.Find(PetClips.StartleCurl) is not { } startle
            || manifest.Find(PetClips.SitUp) is not { } sitUp) return;

        _asleep = curl;
        WakeUp(startle, sitUp);
        EndPose = WatchAndLieDown(sit, musicEnds: (int)Math.Round((score.Finale - score.Ignition) * _fps));
        // Erst nach der Landung übernimmt das PetBrain; bis dahin wäre es sonst weg.
        if (manifest.Find(EndPose) is { } pose) Wait(pose, (int)Math.Ceiling((score.Landing - score.Ignition) * _fps));
    }

    /// <summary>
    /// Alle Bilder, die im Auftritt vorkommen können, gleich zu welchem Lied. Wer sie vorher lädt, muss währenddessen nie auf
    /// die Festplatte warten.
    /// </summary>
    public static IReadOnlyList<PetFrame> FindFrames(PetManifest manifest)
    {
        string[] names = [PetClips.Sit];
        if (HasAll(manifest, WakingClips))
        {
            names = HasAll(manifest, StandingClips)
                ? [.. WakingClips, .. StandingClips, PetClips.LookAround, PetClips.Arch, PetClips.Lie]
                : [.. WakingClips, PetClips.Sit, PetClips.LookUp, PetClips.TurnLeft, PetClips.TurnRight, PetClips.LieDown, PetClips.Lie];
        }
        return [.. names.Select(manifest.Find).OfType<PetClip>()
            .SelectMany(clip => Enumerable.Range(1, clip.Frames).Select(number => new PetFrame(clip.Name, number)))];
    }

    /// <summary>In dieser Haltung endet der Auftritt.</summary>
    public string EndPose { get; } = PetClips.Sit;

    /// <summary>Das Bild zur Zeit <paramref name="time"/> des Starts; null, sobald der Auftritt vorbei ist.</summary>
    public PetPicture? At(TimeSpan time)
    {
        double seconds = time.TotalSeconds;
        double step = (seconds - _wake) * _fps;
        int current = (int)Math.Floor(step);
        if (FrameAt(seconds, current) is not { } frame) return null;

        var picture = new PetPicture(frame, null, 1);
        foreach (int cut in _cuts)
        {
            double mix = (step - cut) / PetBrain.FadeFrames;
            if (mix is > 0 and < 1 && FrameAt(_wake + (cut - 1.0) / _fps, cut - 1) is { } under) picture = new PetPicture(frame, under, mix);
        }
        // Solange es schläft, zählen die Bilder ab dem Beginn des Starts und nicht ab dem Aufwachen.
        double position = IsAsleep(seconds, current) ? Math.Max(0, seconds) * _fps : step;
        var following = FrameAt(seconds + 1.0 / _fps, current + 1);
        if (_cuts.Contains(current + 1) || following is null || following != _manifest.FindNext(frame)) return picture;
        return picture with { Next = following, Progress = position - Math.Floor(position) };
    }

    /// <summary>Die nächsten Bilder ab <paramref name="time"/>, damit sie geladen sind, wenn sie an der Reihe sind.</summary>
    public IReadOnlyList<PetFrame> Upcoming(TimeSpan time, int count)
    {
        var next = new List<PetFrame>(count);
        for (int i = 0; i < count; i++)
        {
            double seconds = time.TotalSeconds + (double)i / _fps;
            if (FrameAt(seconds, (int)Math.Floor((seconds - _wake) * _fps)) is { } frame) next.Add(frame);
        }
        return next;
    }

    private PetFrame? FrameAt(double seconds, int step)
    {
        if (IsAsleep(seconds, step)) return new PetFrame(_asleep.Name, (int)Math.Floor(Math.Max(0, seconds) * _fps) % _asleep.Frames + 1);
        return step < _frames.Count ? _frames[step] : null;
    }

    private bool IsAsleep(double seconds, int step) => _frames.Count == 0 ? seconds < _landing : step < 0;

    private void WakeUp(PetClip startle, PetClip sitUp)
    {
        _cuts.Add(0);
        Play(startle.Name, 1, Math.Min(LastFrameBeforeListening, startle.Frames));
        _cuts.Add(_frames.Count);
        Play(startle.Name, FirstFrameAfterListening, startle.Frames);
        Play(sitUp);
    }

    /// <summary>
    /// Steht auf, schaut sich um und legt sich hin, wenn die Musik ausklingt. Fehlen die Folgen im Stehen, schaut es den
    /// Lichtern im Sitzen zu. Liefert die Haltung danach.
    /// </summary>
    private string WatchAndLieDown(PetClip sit, int musicEnds)
    {
        if (FindAll(StandingClips) is [var standUp, var stand, var circle, var lower])
        {
            Play(standUp);
            if (_manifest.Find(PetClips.LookAround) is { } lookAround) Play(lookAround);
            if (_manifest.Find(PetClips.Arch) is { } arch && Fits(arch, musicEnds)) Play(arch);
            Wait(stand, musicEnds);
            Play(circle);
            Play(lower);
            return PetClips.Lie;
        }
        WatchSitting(musicEnds);
        if (_manifest.Find(PetClips.LieDown) is not { } lieDown) return PetClips.Sit;
        Wait(sit, musicEnds);
        Play(lieDown);
        return PetClips.Lie;
    }

    /// <summary>Schaut im Sitzen den Lichtern nach, solange dafür Zeit ist.</summary>
    private void WatchSitting(int until)
    {
        if (_manifest.Find(PetClips.LookUp) is { } lookUp && Fits(lookUp, until - CountGaze()))
        {
            int hold = lookUp.Hold ?? lookUp.Frames;
            Play(lookUp.Name, 1, hold);
            for (int i = 0; i < CountGaze(); i++) _frames.Add(new PetFrame(lookUp.Name, hold));
            Play(lookUp.Name, hold + 1, lookUp.Frames);
        }
        foreach (string name in new[] { PetClips.TurnLeft, PetClips.TurnRight })
        {
            if (_manifest.Find(name) is { } turn && Fits(turn, until)) Play(turn);
        }
    }

    /// <summary>Bleibt bis <paramref name="until"/> in dieser Haltung und bricht deren Schleife dann ab, wo sie gerade ist.</summary>
    private void Wait(PetClip loop, int until)
    {
        while (_frames.Count < until) Play(loop.Name, 1, Math.Min(loop.Frames, until - _frames.Count));
        _cuts.Add(_frames.Count);
    }

    private bool Fits(PetClip clip, int until) => _frames.Count + clip.Frames <= until;

    private int CountGaze() => (int)(GazeLength.TotalSeconds * _fps);

    private static bool HasAll(PetManifest manifest, string[] names) => names.All(name => manifest.Find(name) is not null);

    private PetClip[] FindAll(params string[] names) => [.. names.Select(_manifest.Find).OfType<PetClip>()];

    private void Play(PetClip clip) => Play(clip.Name, 1, clip.Frames);

    private void Play(string clip, int first, int last)
    {
        for (int number = first; number <= last; number++) _frames.Add(new PetFrame(clip, number));
    }
}
