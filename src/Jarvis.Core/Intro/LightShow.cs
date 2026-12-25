namespace Jarvis.Core.Intro;

/// <summary>Die Lichter im Zimmer, die der Start einzeln schaltet.</summary>
public enum LightCircuit
{
    Tree,
    TreeBlue,
    Garland,
    GarlandColored,
    Window,
    CatTree,
    Stars,
    Bench,
    Lantern,
}

/// <summary>
/// Schaltet die Lichter des Zimmers zur Musik. Beim Aufbau springt das Licht mit jedem Anschlag an eine andere Stelle und
/// erlischt in den Pausen. Ab dem Einsatz antworten sich Gruppen im Takt, und auf dem letzten Schlag bleibt alles an.
/// </summary>
public sealed class LightShow
{
    /// <summary>Glühlämpchen gehen schneller an als aus.</summary>
    private const double AttackSeconds = 0.03;
    private const double DecaySeconds = 0.085;
    /// <summary>Länger leuchtet ein einzelner Anschlag nicht; in einer Pause wird es wieder dunkel.</summary>
    private const double MaxStrikeSeconds = 0.42;
    private const double FillSeconds = 0.1;
    private const int BeatsPerPhrase = 8;
    /// <summary>Nach so vielen Anschlägen kommt je Anschlag ein Licht mehr dazu.</summary>
    private const int StrikesPerStep = 9;
    private const int MaxTogether = 4;
    /// <summary>Lichter eines Anschlags liegen in <see cref="Wander"/> so weit auseinander, dass sie sich im Raum verteilen.</summary>
    private const int Spread = 4;

    /// <summary>Reihenfolge beim Aufbau; Nachbarn liegen in verschiedenen Ecken des Zimmers.</summary>
    private static readonly LightCircuit[] Wander =
    [
        LightCircuit.Stars, LightCircuit.Garland, LightCircuit.Window, LightCircuit.Tree, LightCircuit.Bench,
        LightCircuit.GarlandColored, LightCircuit.CatTree, LightCircuit.TreeBlue, LightCircuit.Lantern,
    ];

    private static readonly LightCircuit[] Warm = [LightCircuit.Tree, LightCircuit.Garland, LightCircuit.Bench, LightCircuit.Lantern];
    private static readonly LightCircuit[] Colored =
        [LightCircuit.TreeBlue, LightCircuit.GarlandColored, LightCircuit.Window, LightCircuit.CatTree, LightCircuit.Stars];
    private static readonly LightCircuit[] LeftSide = [LightCircuit.Garland, LightCircuit.GarlandColored, LightCircuit.Lantern];
    private static readonly LightCircuit[] Middle = [LightCircuit.Tree, LightCircuit.Stars, LightCircuit.CatTree];
    private static readonly LightCircuit[] RightSide = [LightCircuit.Window, LightCircuit.Bench];

    /// <summary>Welche Lichter mit jedem Schlag an sind; nach acht Schlägen kommt das nächste Muster.</summary>
    private static readonly LightCircuit[][][] Patterns =
    [
        [Warm, Colored],
        [LeftSide, Middle, RightSide, [LightCircuit.TreeBlue, LightCircuit.Stars, LightCircuit.CatTree]],
        [[LightCircuit.Tree, LightCircuit.Window], [LightCircuit.TreeBlue, LightCircuit.Bench], [LightCircuit.Garland, LightCircuit.CatTree], [LightCircuit.GarlandColored, LightCircuit.Lantern, LightCircuit.Stars]],
    ];

    /// <summary>Ein Licht ist von <paramref name="On"/> bis <paramref name="Off"/> an.</summary>
    private readonly record struct Burst(double On, double Off);

    private readonly List<Burst>[] _bursts = [.. Enum.GetValues<LightCircuit>().Select(_ => new List<Burst>())];

    public LightShow(IntroScore score)
    {
        ComposeBuildup(score);
        ComposeBeats(score);
        foreach (double fill in score.Fills) Add([LightCircuit.Stars], fill, fill + FillSeconds);
        Add(Wander, score.Finale, double.PositiveInfinity);
    }

    /// <summary>Helligkeit jedes Lichts von 0 bis 1 zur Zeit <paramref name="at"/>, in der Reihenfolge von <see cref="LightCircuit"/>.</summary>
    public double[] ComputeLevels(double at)
    {
        var levels = new double[_bursts.Length];
        for (int i = 0; i < levels.Length; i++)
        {
            foreach (var burst in _bursts[i]) levels[i] = Math.Max(levels[i], ComputeLevel(burst, at));
        }
        return levels;
    }

    private static double ComputeLevel(Burst burst, double at)
    {
        if (at <= burst.On) return 0;
        double risen = Math.Min(1, (Math.Min(at, burst.Off) - burst.On) / AttackSeconds);
        return at <= burst.Off ? risen : risen * Math.Exp((burst.Off - at) / DecaySeconds);
    }

    private void ComposeBuildup(IntroScore score)
    {
        for (int i = 0; i < score.Buildup.Count; i++)
        {
            double on = score.Buildup[i];
            double next = i + 1 < score.Buildup.Count ? score.Buildup[i + 1] : score.Ignition;
            int together = Math.Min(MaxTogether, 1 + i / StrikesPerStep);
            Add(Enumerable.Range(0, together).Select(n => Wander[(i + n * Spread) % Wander.Length]), on, Math.Min(next, on + MaxStrikeSeconds));
        }
    }

    private void ComposeBeats(IntroScore score)
    {
        Add(Wander, score.Beats[0], score.Beats[1]);
        for (int i = 1; i < score.Beats.Count - 1; i++)
        {
            var pattern = Patterns[i / BeatsPerPhrase % Patterns.Length];
            Add(pattern[i % pattern.Length], score.Beats[i], score.Beats[i + 1]);
        }
    }

    private void Add(IEnumerable<LightCircuit> circuits, double on, double off)
    {
        foreach (var circuit in circuits) _bursts[(int)circuit].Add(new Burst(on, off));
    }
}
