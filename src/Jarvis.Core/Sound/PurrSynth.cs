namespace Jarvis.Core.Sound;

/// <summary>
/// Erzeugt ein tiefes, ruhiges Schnurren im Speicher, das sich ohne Naht wiederholen lässt. Wie bei einer Katze folgen die
/// Stöße der Stimmlippen dicht aufeinander, beim Ausatmen lauter und etwas langsamer als beim Einatmen.
/// </summary>
public static class PurrSynth
{
    public const int SampleRate = 44_100;

    private const int Breaths = 4;
    private const double BreathSeconds = 3.0;
    /// <summary>Sehr leise, wie eine Katze im selben Zimmer: kaum lauter als die Musik, die beim Schnurren zurücktritt.</summary>
    private const double Peak = 0.05;
    /// <summary>Kein Stoß gleicht dem anderen ganz, sonst klingt es nach Motor.</summary>
    private const double Unevenness = 0.12;
    private const double PulseSeconds = 0.12;
    /// <summary>Anteil des leisen Luftrauschens an jedem Stoß.</summary>
    private const double AirShare = 0.5;
    private const double AirCutoffHertz = 220;
    private const double AirRiseSeconds = 0.004;
    private const double AirDecaySeconds = 0.015;
    /// <summary>Kleiner als 1: Jeder Atemzug ist schnell da und hält sich lange, statt nur kurz in der Mitte laut zu sein.</summary>
    private const double SwellExponent = 0.7;
    /// <summary>Die Abstände der Stöße schwanken nur um diesen Teil von <see cref="Unevenness"/>, sonst stolpert das Schnurren.</summary>
    private const double RhythmShare = 0.2;
    /// <summary>Fester Startwert: Das Schnurren klingt bei jedem Start gleich.</summary>
    private const int Seed = 25;

    /// <summary>Ein Atemzug, in Sekunden ab seinem Beginn, und wie schnell die Stöße darin aufeinander folgen.</summary>
    private readonly record struct Breath(double Start, double Length, double Loudness, double PulsesPerSecond);

    private static readonly Breath Out = new(0, 1.55, 1, 24), In = new(1.68, 1.12, 0.7, 26.5);

    /// <summary>Was bei jedem Stoß im Körper mitschwingt: Tonhöhe, Stärke und nach wie vielen Sekunden es verklungen ist.</summary>
    private static readonly (double Hertz, double Strength, double Decay)[] Resonances =
        [(48, 0.7, 0.020), (96, 1.0, 0.017), (150, 0.8, 0.014), (225, 0.5, 0.011), (310, 0.2, 0.008)];

    /// <summary>Ein Kanal mit Werten von -1 bis 1; Anfang und Ende sind still.</summary>
    public static float[] Render()
    {
        var samples = new double[(int)(Breaths * BreathSeconds * SampleRate)];
        var random = new Random(Seed);
        for (int i = 0; i < Breaths; i++)
        {
            foreach (var breath in new[] { Out, In })
                AddBreath(samples, breath with { Start = breath.Start + i * BreathSeconds }, random);
        }
        double loudest = samples.Max(Math.Abs);
        return [.. samples.Select(sample => (float)(sample / loudest * Peak))];
    }

    private static void AddBreath(double[] samples, Breath breath, Random random)
    {
        double loudness = breath.Loudness * Vary(random);
        for (double at = 0; at < breath.Length; at += Vary(random, RhythmShare) / breath.PulsesPerSecond)
        {
            // Der Atem schwillt weich an und ab.
            double swell = Math.Pow(Math.Sin(Math.PI * at / breath.Length), SwellExponent);
            AddPulse(samples, breath.Start + at, loudness * swell * Vary(random), random);
        }
    }

    private static void AddPulse(double[] samples, double start, double strength, Random random)
    {
        int first = (int)(start * SampleRate), count = Math.Min((int)(PulseSeconds * SampleRate), samples.Length - first);
        // Ein Tiefpass nimmt dem Rauschen das Zischen.
        double smoothing = 1 - Math.Exp(-2 * Math.PI * AirCutoffHertz / SampleRate), air = 0;
        for (int i = 0; i < count; i++)
        {
            double time = i / (double)SampleRate, value = 0;
            foreach (var (hertz, share, decay) in Resonances)
                value += share * Math.Sin(2 * Math.PI * hertz * time) * Math.Exp(-time / decay);
            air += smoothing * (random.NextDouble() * 2 - 1 - air);
            value += AirShare * air * Math.Min(1, time / AirRiseSeconds) * Math.Exp(-time / AirDecaySeconds);
            samples[first + i] += strength * value;
        }
    }

    /// <summary>Ein Wert um 1, der um den Anteil <paramref name="share"/> von <see cref="Unevenness"/> schwankt.</summary>
    private static double Vary(Random random, double share = 1) => 1 + (random.NextDouble() * 2 - 1) * Unevenness * share;
}
