namespace Jarvis.Core.Intro;

/// <summary>
/// Die Partitur des Starts: wann was geschieht, in Sekunden seit Beginn der Musik. Vor dem großen Einsatz folgen die
/// Lichter jedem Anschlag, danach dem durchgehenden Takt des Lieds.
/// </summary>
/// <param name="Buildup">Anschläge vor dem großen Einsatz.</param>
/// <param name="Beats">Der Takt vom großen Einsatz bis zum Ausklang.</param>
/// <param name="Fills">Anschläge, die zwischen zwei Schläge des Takts fallen.</param>
public sealed record IntroScore(IReadOnlyList<double> Buildup, IReadOnlyList<double> Beats, IReadOnlyList<double> Fills)
{
    private const double MinPrelude = 5;
    private const double MaxPrelude = 15;
    private const double UsualPrelude = 8;
    /// <summary>So lange spielen die Lichter nach dem Einsatz; mit dem Vorspiel klingt das Lied dann nach 30 bis 37 Sekunden aus.</summary>
    private const double ShowSeconds = 21.5;
    private const int BeatsPerPhrase = 8;
    private const double UsualBeat = 0.5;
    /// <summary>So weit darf ein Anschlag neben dem erwarteten Schlag liegen, damit er als dieser Schlag gilt.</summary>
    private const double BeatReach = 0.15;
    private const double SilentIgnition = 5;
    private const int SilentBeats = 16;
    private const double CalmBeforeTakeoff = 1;
    private const double FlightSeconds = 2.2;

    /// <summary>Der große Einsatz: Alles leuchtet, und das Haustier wacht auf.</summary>
    public double Ignition => Beats[0];

    /// <summary>Letzter Schlag der Lichter. Danach bleibt ihr Licht, die Musik klingt aus und das Haustier legt sich hin.</summary>
    public double Finale => Beats[^1];

    /// <summary>Die Kamera fährt zum Startbildschirm.</summary>
    public double Takeoff => Finale + CalmBeforeTakeoff;

    /// <summary>Der Startbildschirm ist da und nimmt Eingaben an.</summary>
    public double Landing => Takeoff + FlightSeconds;

    /// <summary>Ohne Musik oder ohne erkennbare Anschläge läuft eine kürzere Fassung in gleichmäßigem Tempo.</summary>
    public static IntroScore From(MusicCues? cues)
    {
        double[] strikes = cues is null ? [] : [.. cues.Strikes.Select(strike => strike.TotalSeconds)];
        if (strikes.Length == 0) return ComposeSilent();

        double beat = cues!.Beat?.TotalSeconds ?? UsualBeat;
        double ignition = FindIgnition(strikes, cues.FirstHit?.TotalSeconds);
        double[] beats = FollowBeat(strikes, ignition, beat);
        double near = BeatReach * beat;
        return new IntroScore(
            [.. strikes.Where(strike => strike < ignition - near)],
            beats,
            [.. strikes.Where(strike => strike > ignition && strike < beats[^1] && beats.All(at => Math.Abs(at - strike) > near))]);
    }

    private static IntroScore ComposeSilent() => new(
        [.. Enumerable.Range(1, (int)(SilentIgnition / UsualBeat) - 1).Select(i => i * UsualBeat)],
        [.. Enumerable.Range(0, SilentBeats + 1).Select(i => SilentIgnition + i * UsualBeat)],
        []);

    /// <summary>Ein großer Einsatz zu früh ließe keine Zeit für den Aufbau, einer zu spät machte das Warten lang.</summary>
    private static double FindIgnition(double[] strikes, double? hit)
    {
        double start = strikes[0];
        bool IsInTime(double at) => at >= start + MinPrelude && at <= start + MaxPrelude;
        if (hit is { } loud && IsInTime(loud)) return loud;
        double usual = start + UsualPrelude;
        return strikes.Where(IsInTime).DefaultIfEmpty(usual).MinBy(strike => Math.Abs(strike - usual));
    }

    /// <summary>
    /// Zählt den Takt ab dem Einsatz mit und rückt jeden Schlag auf den Anschlag, der dort liegt. So bleiben die Lichter
    /// auch bei einer Band im Takt, die nicht wie ein Metronom spielt, und laufen weiter, wenn sie kurz aussetzt.
    /// </summary>
    private static double[] FollowBeat(double[] strikes, double ignition, double beat)
    {
        int phrases = Math.Max(1, (int)Math.Round(ShowSeconds / beat / BeatsPerPhrase));
        var beats = new double[phrases * BeatsPerPhrase + 1];
        beats[0] = ignition;
        for (int i = 1; i < beats.Length; i++)
        {
            double expected = beats[i - 1] + beat;
            beats[i] = strikes
                .Where(strike => Math.Abs(strike - expected) <= BeatReach * beat)
                .DefaultIfEmpty(expected)
                .MinBy(strike => Math.Abs(strike - expected));
        }
        return beats;
    }
}
