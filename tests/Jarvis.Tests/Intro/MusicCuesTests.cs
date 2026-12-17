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
    public void Analyze_FindsCountInAndFirstHit()
    {
        var mono = Silence(TimeSpan.FromSeconds(5));
        foreach (int ms in new[] { 500, 1000, 1500, 2000 }) AddClick(mono, TimeSpan.FromMilliseconds(ms));
        AddSong(mono, TimeSpan.FromMilliseconds(2500));

        var cues = MusicCues.Analyze(mono, SampleRate);

        Assert.Equal(4, cues.CountIn.Count);
        AssertNear(TimeSpan.FromMilliseconds(500), cues.CountIn[0]);
        AssertNear(TimeSpan.FromMilliseconds(1000), cues.CountIn[1]);
        AssertNear(TimeSpan.FromMilliseconds(1500), cues.CountIn[2]);
        AssertNear(TimeSpan.FromMilliseconds(2000), cues.CountIn[3]);
        AssertNear(TimeSpan.FromMilliseconds(2500), cues.FirstHit);
    }

    [Fact]
    public void Analyze_HitStartingInsideAFrameAddsNoBeat()
    {
        // Setzt der Einsatz spät in einem Messfenster ein, ist dieses Fenster nur halb laut und darf nicht als Schlag zählen.
        var mono = Silence(TimeSpan.FromSeconds(5));
        foreach (int ms in new[] { 500, 1000, 1500, 2000 }) AddClick(mono, TimeSpan.FromMilliseconds(ms));
        AddSong(mono, TimeSpan.FromMilliseconds(2508));

        var cues = MusicCues.Analyze(mono, SampleRate);

        Assert.Equal(4, cues.CountIn.Count);
        AssertNear(TimeSpan.FromMilliseconds(2508), cues.FirstHit);
    }

    [Fact]
    public void Analyze_FindsBeatsThatSwellOverSeveralFrames()
    {
        // Hi-Hats schwellen oft über mehrere Messfenster an, ohne dass ein einzelnes Fenster dreimal so laut ist wie das vorige.
        var mono = Silence(TimeSpan.FromSeconds(5));
        var beats = new[] { 500, 1000, 1500, 2000 }.Select(ms => TimeSpan.FromMilliseconds(ms)).ToList();
        foreach (var at in beats) AddSwellingClick(mono, at);
        AddSong(mono, TimeSpan.FromMilliseconds(2500));

        var cues = MusicCues.Analyze(mono, SampleRate);

        Assert.Equal(beats.Count, cues.CountIn.Count);
        for (int i = 0; i < beats.Count; i++) Assert.InRange(cues.CountIn[i], beats[i], beats[i] + SwellLength);
        AssertNear(TimeSpan.FromMilliseconds(2500), cues.FirstHit);
    }

    [Fact]
    public void Analyze_Silence_HasNoCues()
    {
        var cues = MusicCues.Analyze(Silence(TimeSpan.FromSeconds(5)), SampleRate);

        Assert.Empty(cues.CountIn);
        Assert.Null(cues.FirstHit);
    }

    [Fact]
    public void Analyze_LoudFromStart_HitsAtZero()
    {
        var mono = Silence(TimeSpan.FromSeconds(5));
        AddSong(mono, TimeSpan.Zero);

        var cues = MusicCues.Analyze(mono, SampleRate);

        Assert.Empty(cues.CountIn);
        Assert.NotNull(cues.FirstHit);
        Assert.True(cues.FirstHit <= Tolerance);
    }

    [Fact]
    public void Analyze_OnlyLooksAtWindow()
    {
        var mono = Silence(MusicCues.AnalysisWindow + TimeSpan.FromSeconds(10));
        AddSong(mono, TimeSpan.FromSeconds(25));

        var cues = MusicCues.Analyze(mono, SampleRate);

        Assert.Empty(cues.CountIn);
        Assert.Null(cues.FirstHit);
    }

    private static float[] Silence(TimeSpan length) => new float[SampleIndex(length)];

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
