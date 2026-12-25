using Jarvis.Core.Intro;

namespace Jarvis.Tests.Intro;

public class MusicCuesTests
{
    private const int SampleRate = 44_100;
    private const float ClickLevel = 0.2f;
    private const float SongLevel = 0.8f;
    private const double SongFrequency = 110;
    private static readonly TimeSpan ClickLength = TimeSpan.FromMilliseconds(5);
    private static readonly TimeSpan SwellLength = TimeSpan.FromMilliseconds(40);
    /// <summary>Pegelverdopplungen beim Anschwellen; jedes 10-ms-Fenster ist dann nur etwa doppelt so laut wie das vorige.</summary>
    private const int SwellDoublings = 4;
    private static readonly TimeSpan Tolerance = TimeSpan.FromMilliseconds(20);

    [Fact]
    public void Analyze_FindsEveryStrikeAndTheFirstHit()
    {
        var beats = Beats(500, 1000, 1500, 2000);
        var mono = Silence(TimeSpan.FromSeconds(5));
        foreach (var at in beats) AddClick(mono, at);
        AddSong(mono, TimeSpan.FromMilliseconds(2500));

        var cues = MusicCues.Analyze(mono, SampleRate);

        Assert.Equal(5, cues.Strikes.Count);
        for (int i = 0; i < beats.Count; i++) AssertNear(beats[i], cues.Strikes[i]);
        AssertNear(TimeSpan.FromMilliseconds(2500), cues.Strikes[4]);
        AssertNear(TimeSpan.FromMilliseconds(2500), cues.FirstHit);
    }

    [Fact]
    public void Analyze_FindsStrikesInsideARingingChord()
    {
        // Eine Gitarre klingt weiter, während sie neu angeschlagen wird: Der Pegel bleibt gleich, nur der Klang ändert sich.
        var mono = Silence(TimeSpan.FromSeconds(4));
        var strikes = Beats(500, 1000, 1500, 2000, 2500);
        double[] notes = [220, 330, 262, 392, 294];
        for (int i = 0; i < strikes.Count; i++) AddNote(mono, strikes[i], TimeSpan.FromMilliseconds(500), notes[i]);

        var cues = MusicCues.Analyze(mono, SampleRate);

        foreach (var expected in strikes) Assert.Contains(cues.Strikes, at => (at - expected).Duration() <= Tolerance);
    }

    [Fact]
    public void Analyze_FindsBeatsThatSwellOverSeveralFrames()
    {
        // Hi-Hats schwellen oft über mehrere Messfenster an, ohne dass ein einzelnes Fenster dreimal so laut ist wie das vorige.
        var mono = Silence(TimeSpan.FromSeconds(5));
        var beats = Beats(500, 1000, 1500, 2000);
        foreach (var at in beats) AddSwellingClick(mono, at);
        AddSong(mono, TimeSpan.FromMilliseconds(2500));

        var cues = MusicCues.Analyze(mono, SampleRate);

        foreach (var at in beats) Assert.Contains(cues.Strikes, strike => strike >= at - Tolerance && strike <= at + SwellLength + Tolerance);
        AssertNear(TimeSpan.FromMilliseconds(2500), cues.FirstHit);
    }

    [Theory]
    [InlineData(1000, 800)]
    [InlineData(100, 0)]
    public void Analyze_StartsShortlyBeforeTheFirstSound(int firstSound, int expected)
    {
        // Auch ein leiser Anfang gehört zum Lied; abgeschnitten wird nur, was wirklich still ist.
        var mono = Silence(TimeSpan.FromSeconds(5));
        AddNote(mono, TimeSpan.FromMilliseconds(firstSound), TimeSpan.FromMilliseconds(500), 220);
        AddSong(mono, TimeSpan.FromMilliseconds(2500));

        var cues = MusicCues.Analyze(mono, SampleRate);

        AssertNear(TimeSpan.FromMilliseconds(expected), cues.Start);
        Assert.Equal(TimeSpan.Zero, MusicCues.Analyze(Silence(TimeSpan.FromSeconds(1)), SampleRate).Start);
    }

    [Fact]
    public void Analyze_NoiseBeforeTheSong_IsNoStrike()
    {
        // Liveaufnahmen und digitalisierte Platten rauschen vor dem ersten Ton; ein Anschlag dort zöge den Aufbau vor.
        var mono = Silence(TimeSpan.FromSeconds(8));
        AddNoise(mono, level: 0.003f);
        AddSong(mono, TimeSpan.FromSeconds(4));

        var cues = MusicCues.Analyze(mono, SampleRate);

        AssertNear(TimeSpan.FromSeconds(4), cues.Strikes[0]);
    }

    [Theory]
    [InlineData(400)]
    [InlineData(533)]
    [InlineData(700)]
    public void Analyze_MeasuresTheBeat(int beat)
    {
        // Zwischen den Schlägen liegen leisere halbe; das Maß ist trotzdem der ganze Schlag.
        var mono = Silence(TimeSpan.FromSeconds(20));
        for (int at = 300; at < 19_000; at += beat)
        {
            AddNote(mono, TimeSpan.FromMilliseconds(at), TimeSpan.FromMilliseconds(beat / 2), 220);
            AddClick(mono, TimeSpan.FromMilliseconds(at + beat / 2 + 20));
        }

        var cues = MusicCues.Analyze(mono, SampleRate);

        Assert.NotNull(cues.Beat);
        Assert.InRange(cues.Beat.Value.TotalMilliseconds, beat - 12, beat + 12);
    }

    [Fact]
    public void Analyze_OneLongTone_HasNoBeat()
    {
        var mono = Silence(TimeSpan.FromSeconds(10));
        AddSong(mono, TimeSpan.FromSeconds(1));

        Assert.Null(MusicCues.Analyze(mono, SampleRate).Beat);
    }

    [Fact]
    public void Analyze_Silence_HasNoCues()
    {
        var cues = MusicCues.Analyze(Silence(TimeSpan.FromSeconds(5)), SampleRate);

        Assert.Empty(cues.Strikes);
        Assert.Null(cues.FirstHit);
    }

    [Fact]
    public void Analyze_LoudFromStart_HitsAtZero()
    {
        var mono = Silence(TimeSpan.FromSeconds(5));
        AddSong(mono, TimeSpan.Zero);

        var cues = MusicCues.Analyze(mono, SampleRate);

        AssertNear(TimeSpan.Zero, Assert.Single(cues.Strikes));
        AssertNear(TimeSpan.Zero, cues.FirstHit);
    }

    [Fact]
    public void Analyze_OnlyLooksAtWindow()
    {
        var mono = Silence(MusicCues.AnalysisWindow + TimeSpan.FromSeconds(10));
        AddSong(mono, MusicCues.AnalysisWindow + TimeSpan.FromSeconds(5));

        var cues = MusicCues.Analyze(mono, SampleRate);

        Assert.Empty(cues.Strikes);
        Assert.Null(cues.FirstHit);
    }

    [Fact]
    public void Analyze_TooShortForOneFrame_HasNoCues() => Assert.Empty(MusicCues.Analyze(new float[3], SampleRate).Strikes);

    private static List<TimeSpan> Beats(params int[] milliseconds) => milliseconds.Select(ms => TimeSpan.FromMilliseconds(ms)).ToList();

    /// <summary>Ein Ton mit Obertönen, der sofort voll da ist und gleich laut bleibt.</summary>
    private static void AddNote(float[] mono, TimeSpan from, TimeSpan length, double frequency)
    {
        int start = SampleIndex(from);
        int end = Math.Min(mono.Length, start + SampleIndex(length));
        for (int i = start; i < end; i++)
        {
            double sum = 0;
            for (int harmonic = 1; harmonic <= 12; harmonic++) sum += Math.Sin(2 * Math.PI * harmonic * frequency * (i - start) / SampleRate) / harmonic;
            mono[i] = (float)(SongLevel * sum / 2);
        }
    }

    private static float[] Silence(TimeSpan length) => new float[SampleIndex(length)];

    private static void AddNoise(float[] mono, float level)
    {
        var random = new Random(1);
        for (int i = 0; i < mono.Length; i++) mono[i] += level * (2 * random.NextSingle() - 1);
    }

    private static void AddClick(float[] mono, TimeSpan at)
    {
        int start = SampleIndex(at);
        int end = Math.Min(mono.Length, start + SampleIndex(ClickLength));
        for (int i = start; i < end; i++) mono[i] = ClickLevel;
    }

    /// <summary>Steigt über <see cref="SwellLength"/> exponentiell auf <see cref="ClickLevel"/> und hält dann kurz.</summary>
    private static void AddSwellingClick(float[] mono, TimeSpan at)
    {
        int start = SampleIndex(at);
        int swell = SampleIndex(SwellLength);
        int end = Math.Min(mono.Length, start + swell + SampleIndex(ClickLength));
        for (int i = start; i < end; i++)
        {
            double progress = Math.Min(1, (double)(i - start) / swell);
            mono[i] = ClickLevel * (float)Math.Pow(2, SwellDoublings * (progress - 1));
        }
    }

    private static void AddSong(float[] mono, TimeSpan from)
    {
        int start = SampleIndex(from);
        for (int i = start; i < mono.Length; i++)
        {
            mono[i] = SongLevel * (float)Math.Sin(2 * Math.PI * SongFrequency * (i - start) / SampleRate);
        }
    }

    private static int SampleIndex(TimeSpan at) => (int)(at.Ticks * SampleRate / TimeSpan.TicksPerSecond);

    private static void AssertNear(TimeSpan expected, TimeSpan? actual)
    {
        Assert.NotNull(actual);
        Assert.InRange(actual.Value, expected - Tolerance, expected + Tolerance);
    }
}
