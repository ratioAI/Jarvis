namespace Jarvis.Core.Intro;

/// <summary>
/// Einsätze der Startmusik, an denen sich das Intro ausrichtet: jeder Anschlag, der erste große Einsatz und der Takt.
/// Ein Anschlag ändert den Klang, auch wenn der Pegel gleich bleibt, etwa bei einer Gitarre, die noch ausklingt; deshalb
/// zählt, wie viel in den einzelnen Tonhöhen neu dazukommt. Der große Einsatz ist dagegen ein Sprung der Lautstärke.
/// </summary>
public sealed record MusicCues(IReadOnlyList<TimeSpan> Strikes, TimeSpan? FirstHit)
{
    /// <summary>Musik ohne Einsätze, etwa Stille oder ein Lied, zu dem kein Intro mehr läuft.</summary>
    public static readonly MusicCues None = new([], null);

    /// <summary>Nur der Anfang zählt; was danach kommt, liegt hinter dem Intro.</summary>
    public static readonly TimeSpan AnalysisWindow = TimeSpan.FromSeconds(45);

    private static readonly TimeSpan FrameLength = TimeSpan.FromMilliseconds(10);
    private const double SilentPeak = 0.01;
    /// <summary>So viel Stille bleibt vor dem ersten Ton stehen, damit er nicht abgeschnitten klingt.</summary>
    private static readonly TimeSpan Breath = TimeSpan.FromMilliseconds(200);
    private const double HitShareOfPeak = 0.5;
    private const double HitJumpFactor = 4;
    private const int HitLookbackFrames = 10;

    /// <summary>Gut 20 ms bei 44,1 kHz: fein genug für den Zeitpunkt und lang genug, um tiefe Töne zu trennen.</summary>
    private const int SpectrumSamples = 1024;
    /// <summary>Staucht laute Tonhöhen, damit ein leiser Anschlag neben einem lauten Ton nicht untergeht.</summary>
    private const double Compression = 200;
    /// <summary>Mit dem vorletzten Fenster verglichen, weil ein Anschlag über zwei Fenster anschwillt.</summary>
    private const int ChangeFrames = 2;
    private const int StrikeSpacingFrames = 6;
    private const int SurroundingFrames = 150;
    private const double DeviationsAboveMean = 0.5;
    private const double MinChange = 0.08;

    /// <summary>Ein Schlag zwischen 75 und 170 je Minute; das Doppelte und die Hälfte klingen auch nach Takt, sähen aber hektisch oder träge aus.</summary>
    private const int MinBeatFrames = 35;
    private const int MaxBeatFrames = 80;
    /// <summary>So ähnlich muss sich die Musik nach einem Schlag selbst sein, damit ein Takt erkannt ist.</summary>
    private const double MinBeatLikeness = 0.1;

    /// <summary>Ab hier lohnt das Abspielen; davor ist die Datei still.</summary>
    public TimeSpan Start { get; init; }

    /// <summary>Länge eines Schlags; null, wenn die Musik keinen erkennbaren Takt hat.</summary>
    public TimeSpan? Beat { get; init; }

    /// <summary>Erwartet die Samples gemischt auf einen Kanal; ausgewertet wird höchstens das Analysefenster.</summary>
    public static MusicCues Analyze(ReadOnlySpan<float> mono, int sampleRate)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleRate);
        var window = mono[..Math.Min(mono.Length, CountSamples(AnalysisWindow, sampleRate))];
        int frameSamples = Math.Max(1, CountSamples(FrameLength, sampleRate));
        double[] levels = MeasureLevels(window, frameSamples);
        double peak = levels.Length == 0 ? 0 : levels.Max();
        if (peak < SilentPeak) return None;

        TimeSpan StartOf(int frame) => TimeSpan.FromTicks((long)frame * frameSamples * TimeSpan.TicksPerSecond / sampleRate);
        int firstSound = Array.FindIndex(levels, level => level >= SilentPeak);
        // Rauschen vor dem Lied gilt noch nicht als Ton, fiele nach völliger Stille aber als Anschlag auf.
        double[] changes = MeasureChanges(window, frameSamples);
        var strikes = FindStrikes(changes).Where(frame => frame >= firstSound - StrikeSpacingFrames);
        var start = StartOf(firstSound) - Breath;
        return new MusicCues([.. strikes.Select(StartOf)], StartOf(FindFirstHit(levels, peak)))
        {
            Start = start > TimeSpan.Zero ? start : TimeSpan.Zero,
            Beat = MeasureBeat(changes) is { } beat ? StartOf(beat) : null,
        };
    }

    private static double[] MeasureLevels(ReadOnlySpan<float> window, int frameSamples)
    {
        var levels = new double[(window.Length + frameSamples - 1) / frameSamples];
        for (int frame = 0; frame < levels.Length; frame++)
        {
            int start = frame * frameSamples;
            var samples = window.Slice(start, Math.Min(frameSamples, window.Length - start));
            double sum = 0;
            foreach (float sample in samples) sum += sample * sample;
            levels[frame] = Math.Sqrt(sum / samples.Length);
        }
        return levels;
    }

    /// <summary>
    /// Ein lauter Ausklang davor soll nicht als Einsatz gelten, deshalb braucht der Einsatz einen Sprung gegenüber
    /// der Zeit davor. Steigt das Lied nur langsam an, gilt das erste laute Fenster.
    /// </summary>
    private static int FindFirstHit(double[] levels, double peak)
    {
        double loud = HitShareOfPeak * peak;
        for (int i = 0; i < levels.Length; i++)
        {
            if (levels[i] >= loud && levels[i] >= HitJumpFactor * AverageLevelsBefore(levels, i)) return i;
        }
        return Array.FindIndex(levels, level => level >= loud);
    }

    /// <summary>Vor dem Lied herrscht Stille, deshalb zählen fehlende Fenster am Anfang als null.</summary>
    private static double AverageLevelsBefore(double[] levels, int frame)
    {
        double sum = 0;
        for (int i = Math.Max(0, frame - HitLookbackFrames); i < frame; i++) sum += levels[i];
        return sum / HitLookbackFrames;
    }

    /// <summary>Je Fenster, wie viel über alle Tonhöhen gemittelt lauter wurde. Vor dem Lied herrscht Stille.</summary>
    private static double[] MeasureChanges(ReadOnlySpan<float> window, int frameSamples)
    {
        var spectrum = new Spectrum(SpectrumSamples);
        // Nur Fenster, die ganz in die Aufnahme passen: Ihr abgeschnittenes Ende klänge sonst wie ein Anschlag.
        var changes = new double[Math.Max(0, (window.Length - SpectrumSamples / 2) / frameSamples)];
        var recent = new double[ChangeFrames][];
        for (int i = 0; i < ChangeFrames; i++) recent[i] = new double[spectrum.Bands];
        for (int frame = 0; frame < changes.Length; frame++)
        {
            double[] before = recent[frame % ChangeFrames];
            double[] now = spectrum.Measure(window, center: frame * frameSamples);
            double sum = 0;
            for (int band = 0; band < now.Length; band++)
            {
                now[band] = Math.Log(1 + Compression * now[band]);
                sum += Math.Max(0, now[band] - before[band]);
            }
            changes[frame] = sum / now.Length;
            recent[frame % ChangeFrames] = now;
        }
        return changes;
    }

    /// <summary>Ein Anschlag ist die stärkste Änderung weit und breit und hebt sich von der Umgebung ab.</summary>
    private static List<int> FindStrikes(double[] changes)
    {
        var strikes = new List<int>();
        for (int i = 0; i < changes.Length; i++)
        {
            if (changes[i] <= MinChange || changes[i] < Surroundings(changes, i, StrikeSpacingFrames).Max()) continue;
            if (strikes.Count > 0 && i - strikes[^1] <= StrikeSpacingFrames) continue;
            var around = Surroundings(changes, i, SurroundingFrames);
            double mean = around.Average();
            double deviation = Math.Sqrt(around.Average(change => (change - mean) * (change - mean)));
            if (changes[i] > mean + DeviationsAboveMean * deviation) strikes.Add(i);
        }
        return strikes;
    }

    /// <summary>Der Abstand in Fenstern, nach dem sich die Anschläge am ähnlichsten wiederholen.</summary>
    private static int? MeasureBeat(double[] changes)
    {
        if (changes.Length <= 2 * MaxBeatFrames) return null;
        double mean = changes.Average();
        double Likeness(int distance)
        {
            double sum = 0;
            for (int i = distance; i < changes.Length; i++) sum += (changes[i] - mean) * (changes[i - distance] - mean);
            return sum;
        }
        double itself = Likeness(0);
        int beat = Enumerable.Range(MinBeatFrames, MaxBeatFrames - MinBeatFrames + 1).MaxBy(Likeness);
        return itself > 0 && Likeness(beat) >= MinBeatLikeness * itself ? beat : null;
    }

    private static ArraySegment<double> Surroundings(double[] values, int center, int reach)
    {
        int first = Math.Max(0, center - reach);
        return new ArraySegment<double>(values, first, Math.Min(values.Length, center + reach + 1) - first);
    }

    private static int CountSamples(TimeSpan length, int sampleRate) =>
        (int)(length.Ticks * sampleRate / TimeSpan.TicksPerSecond);
}
