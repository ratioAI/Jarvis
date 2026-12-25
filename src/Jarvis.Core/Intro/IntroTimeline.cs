using Jarvis.Core.Pet;

namespace Jarvis.Core.Intro;

/// <summary>
/// Berechnet den Start als reine Funktion der Zeit. So folgt das Bild genau der Audioposition, und die Vorschau kann
/// jeden Zeitpunkt zeichnen, ohne den Start abzuspielen.
/// </summary>
public sealed class IntroTimeline
{
    /// <summary>Beim Überspringen schließt sich ein schwarzer Vorhang; dahinter steht dann schon der Startbildschirm.</summary>
    public static readonly TimeSpan CurtainClose = TimeSpan.FromMilliseconds(150);
    private static readonly TimeSpan CurtainOpen = TimeSpan.FromMilliseconds(250);

    private const double RoomLightAttack = 0.06;
    private const double RoomLightLevel = 0.46;
    private const double IgnitionGlare = 0.42;
    private const double IgnitionGlareSeconds = 2.2;
    private const double BeatGlare = 0.07;
    private const double BeatGlareSeconds = 0.3;
    private const double SettleSeconds = 2;

    /// <summary>Bis zum Einsatz: gerade genug, dass es sich vom dunklen Zimmer abhebt, aber nicht zu erkennen ist.</summary>
    private static readonly LightColor Moon = new(0.0004, 0.0005, 0.0010);
    /// <summary>So viel lassen die Lichterketten vor dem Einsatz von seinem Umriss ahnen.</summary>
    private const double OutlineShare = 0.03;
    private const double RoomLightOnPet = 1.5;
    /// <summary>Dieser Teil jedes Lichts kommt über Wände und Boden auch vorn bei ihm an.</summary>
    private const double Bounce = 0.10;

    private readonly LightShow _lights;
    private TimeSpan? _skippedAt;

    public IntroTimeline(IntroScore score)
    {
        Score = score;
        _lights = new LightShow(score);
        End = TimeSpan.FromSeconds(score.Landing);
    }

    public IntroScore Score { get; }

    public TimeSpan End { get; private set; }

    /// <summary>Überspringt den Rest. Ab dem Abflug ändert das nichts mehr: Der Startbildschirm kommt dann ohnehin gleich.</summary>
    /// <returns>Ob übersprungen wurde.</returns>
    public bool SkipAt(TimeSpan time)
    {
        if (_skippedAt is not null || time.TotalSeconds >= Score.Takeoff) return false;
        _skippedAt = time;
        End = time + CurtainClose + CurtainOpen;
        return true;
    }

    /// <summary>Steht der fertige Startbildschirm? Beim Überspringen schon hinter dem geschlossenen Vorhang.</summary>
    public bool HasLandedAt(TimeSpan time) =>
        _skippedAt is { } skip ? time >= skip + CurtainClose : time.TotalSeconds >= Score.Landing;

    /// <param name="time">Zeit seit dem Start der Musik; ohne Musik seit dem Start der Zeitleiste.</param>
    public IntroFrame ComputeFrame(TimeSpan time)
    {
        double curtain = ComputeCurtain(time);
        bool isFinished = time >= End;
        if (_skippedAt is not null && HasLandedAt(time)) return Draw(Score.Landing + HomeEntrance.LengthSeconds, curtain, isFinished);
        return Draw(time.TotalSeconds, curtain, isFinished);
    }

    private double ComputeCurtain(TimeSpan time)
    {
        if (_skippedAt is not { } skip || time <= skip) return 0;
        var closed = skip + CurtainClose;
        return time <= closed ? Ease.Out((time - skip) / CurtainClose) : 1 - Ease.InOut((time - closed) / CurtainOpen);
    }

    private IntroFrame Draw(double t, double curtain, bool isFinished)
    {
        double[] lights = _lights.ComputeLevels(t);
        double roomLight = ComputeRoomLight(t);
        double settled = Ease.InOut((t - Score.Finale) / SettleSeconds);
        return new IntroFrame
        {
            Curtain = curtain,
            Flight = Ease.InOut((t - Score.Takeoff) / (Score.Landing - Score.Takeoff)),
            Lights = lights,
            RoomLight = roomLight,
            Settled = settled,
            PetLight = PetLight.Mix(ComputePetLight(t, lights, roomLight), PetLight.Calm, settled),
            SinceTakeoff = t - Score.Takeoff,
            IsFinished = isFinished,
        };
    }

    /// <summary>Auf dem Einsatz strahlt das Zimmer auf, danach hebt jeder Schlag das Licht ein wenig an.</summary>
    private double ComputeRoomLight(double t)
    {
        if (t <= Score.Ignition) return 0;
        double glare = IgnitionGlare * Ease.Pulse(t, Score.Ignition, IgnitionGlareSeconds);
        double beat = Score.Beats.LastOrDefault(at => at <= t);
        return Math.Min(1, (t - Score.Ignition) / RoomLightAttack) * (RoomLightLevel + glare + BeatGlare * Ease.Pulse(t, beat, BeatGlareSeconds));
    }

    /// <summary>Bis zum Einsatz leuchten die Lichter nur hinter dem Haustier, danach fällt jedes aus seiner Richtung auf das Fell.</summary>
    private PetLight ComputePetLight(double t, double[] lights, double roomLight)
    {
        var lamps = Enumerable.Range(0, lights.Length).Select(i => ComputeLamp((LightCircuit)i, lights[i])).Aggregate(Add);
        if (t <= Score.Ignition)
            return new PetLight(Moon, Moon + lamps.Behind * OutlineShare, Moon + lamps.Left * OutlineShare, Moon + lamps.Near * OutlineShare);

        var room = LightColor.White * Math.Min(1, Math.Pow(RoomLightOnPet * roomLight, LightColor.ScreenGamma));
        var front = room + (lamps.Behind + lamps.Left + lamps.Near) * Bounce;
        return new PetLight(LimitToCalm(front), room + lamps.Behind, room + lamps.Left, room + lamps.Near);
    }

    private static PetLight Add(PetLight a, PetLight b) => new(a.Front + b.Front, a.Behind + b.Behind, a.Left + b.Left, a.Near + b.Near);

    private static LightColor LimitToCalm(LightColor light) => new(Math.Min(1, light.Red), Math.Min(1, light.Green), Math.Min(1, light.Blue));

    /// <summary>Von wo und in welcher Farbe ein Licht das Haustier trifft; es liegt vor dem Fenster, Baum und Girlande sind links.</summary>
    private static PetLight ComputeLamp(LightCircuit circuit, double level) => circuit switch
    {
        LightCircuit.Tree => new PetLight { Left = new LightColor(0.90, 0.64, 0.34) * level },
        LightCircuit.TreeBlue => new PetLight { Left = new LightColor(0.10, 0.32, 1.50) * level },
        LightCircuit.Garland => new PetLight { Left = new LightColor(0.50, 0.36, 0.20) * level },
        LightCircuit.GarlandColored => new PetLight { Left = new LightColor(0.55, 0.32, 0.60) * level },
        LightCircuit.Lantern => new PetLight { Left = new LightColor(0.45, 0.31, 0.17) * level, Behind = new LightColor(0.25, 0.17, 0.09) * level },
        LightCircuit.Window => new PetLight { Behind = new LightColor(0.60, 0.75, 1.30) * level },
        LightCircuit.Bench => new PetLight { Behind = new LightColor(0.95, 0.66, 0.34) * level },
        LightCircuit.Stars => new PetLight { Behind = new LightColor(0.40, 0.18, 0.08) * level },
        LightCircuit.CatTree => new PetLight { Near = new LightColor(1.10, 0.90, 1.05) * level },
        _ => throw new ArgumentOutOfRangeException(nameof(circuit), circuit, null),
    };
}
