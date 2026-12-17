namespace Jarvis.Core.Intro;

/// <summary>
/// Einsätze der Startmusik, an denen sich das Intro ausrichtet: die Schläge des Einzählers und der erste große Einsatz.
/// Gemessen wird nur der Pegel in kurzen Fenstern, weil ein Einsatz im Lied fast immer ein plötzlicher Lautstärkesprung ist.
/// </summary>
public sealed record MusicCues(IReadOnlyList<TimeSpan> CountIn, TimeSpan? FirstHit)
{
    /// <summary>Nur der Anfang zählt; ein Einsatz nach so langer Zeit läge ohnehin hinter dem Intro.</summary>
    public static readonly TimeSpan AnalysisWindow = TimeSpan.FromSeconds(20);

    private static readonly TimeSpan FrameLength = TimeSpan.FromMilliseconds(10);
    private const double SilentPeak = 0.01;
    private const double HitShareOfPeak = 0.5;
    private const double HitJumpFactor = 4;
    private const int HitLookbackFrames = 10;
    private const double BeatShareOfPeak = 0.05;
    private const double BeatJumpFactor = 3;
    /// <summary>Hi-Hats schwellen oft über drei, vier Fenster an; ein Schlag misst sich deshalb am leisesten der letzten 50 ms.</summary>
    private const int BeatRiseFrames = 5;
    private static readonly TimeSpan MinBeatSpacing = TimeSpan.FromMilliseconds(150);

    /// <summary>Erwartet die Samples gemischt auf einen Kanal; ausgewertet wird höchstens das Analysefenster.</summary>
    public static MusicCues Analyze(ReadOnlySpan<float> mono, int sampleRate)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleRate);
        int frameSamples = Math.Max(1, CountSamples(FrameLength, sampleRate));
        double[] levels = MeasureLevels(mono, sampleRate, frameSamples);
        double peak = levels.Length == 0 ? 0 : levels.Max();
        if (peak < SilentPeak) return new MusicCues([], null);

        int hit = FindFirstHit(levels, peak);
        var beats = FindCountIn(levels, peak, hit, frameSamples, sampleRate);
        return new MusicCues(beats, GetFrameStart(hit, frameSamples, sampleRate));
    }

    private static double[] MeasureLevels(ReadOnlySpan<float> mono, int sampleRate, int frameSamples)
    {
        var window = mono[..Math.Min(mono.Length, CountSamples(AnalysisWindow, sampleRate))];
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
    /// Ein lauter Ausklang des Einzählers soll nicht als Einsatz gelten, deshalb braucht der Einsatz einen Sprung gegenüber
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

    /// <summary>
    /// Ein Schlag muss den gleichen Abstand auch zum Einsatz halten: Beginnt der Einsatz spät in einem Fenster, ist dieses
    /// nur halb laut und sähe sonst wie ein eigener Schlag aus.
    /// </summary>
    private static List<TimeSpan> FindCountIn(double[] levels, double peak, int hit, int frameSamples, int sampleRate)
    {
        var beats = new List<TimeSpan>();
        double audible = BeatShareOfPeak * peak;
        TimeSpan hitAt = GetFrameStart(hit, frameSamples, sampleRate);
        for (int i = 0; i < hit; i++)
        {
            if (levels[i] < audible || levels[i] < BeatJumpFactor * FindQuietestLevelBefore(levels, i)) continue;
            TimeSpan at = GetFrameStart(i, frameSamples, sampleRate);
            bool isFarFromLastBeat = beats.Count == 0 || at - beats[^1] >= MinBeatSpacing;
            bool isFarFromHit = hitAt - at >= MinBeatSpacing;
            if (isFarFromLastBeat && isFarFromHit) beats.Add(at);
        }
        return beats;
    }

    /// <summary>Vor dem ersten Fenster herrscht Stille, deshalb gilt dort null.</summary>
    private static double FindQuietestLevelBefore(double[] levels, int frame)
    {
        if (frame == 0) return 0;
        double quietest = double.MaxValue;
        for (int i = Math.Max(0, frame - BeatRiseFrames); i < frame; i++) quietest = Math.Min(quietest, levels[i]);
        return quietest;
    }

    private static int CountSamples(TimeSpan length, int sampleRate) =>
        (int)(length.Ticks * sampleRate / TimeSpan.TicksPerSecond);

    private static TimeSpan GetFrameStart(int frame, int frameSamples, int sampleRate) =>
        TimeSpan.FromTicks((long)frame * frameSamples * TimeSpan.TicksPerSecond / sampleRate);
}
