using Jarvis.Core.Intro;

namespace Jarvis.Tests.Intro;

public class IntroScoreTests
{
    [Fact]
    public void From_IgnitesOnTheFirstHit()
    {
        var score = IntroScore.From(Cues([1, 9.4], hit: 9.4));

        Assert.Equal([1], score.Buildup);
        Assert.Equal(9.4, score.Ignition);
        Assert.Equal(9.4, score.Beats[0]);
    }

    [Theory]
    [InlineData(2.0)]
    [InlineData(18.5)]
    public void From_HitTooEarlyOrTooLate_IgnitesOnAStrikeAfterEightSeconds(double hit)
    {
        var score = IntroScore.From(Cues([1, hit, 9.2], hit));

        Assert.Equal(9.2, score.Ignition);
    }

    [Fact]
    public void From_FollowsTheBeatOfTheMusic_EvenWhenItDrifts()
    {
        // Eine Band spielt nicht wie ein Metronom: Die Schläge liegen immer etwas weiter auseinander als gemessen.
        var strikes = new List<double> { 1 };
        for (int i = 0; i < 60; i++) strikes.Add(10 + i * 0.51);

        var score = IntroScore.From(Cues([.. strikes], hit: 10, beat: 0.5));

        for (int i = 0; i < score.Beats.Count; i++) Assert.Equal(10 + i * 0.51, score.Beats[i], 0.001);
    }

    [Fact]
    public void From_KeepsTheBeatWhereTheMusicPauses()
    {
        var score = IntroScore.From(Cues([1, 10, 10.5, 12.5], hit: 10, beat: 0.5));

        Assert.Equal([10, 10.5, 11, 11.5, 12, 12.5, 13], score.Beats.Take(7), new Within(0.001));
    }

    [Fact]
    public void From_CollectsTheStrikesBetweenTheBeats()
    {
        var score = IntroScore.From(Cues([1, 10, 10.25, 10.5, 11.02, 11.3], hit: 10, beat: 0.5));

        Assert.Equal([10.25, 11.3], score.Fills);
    }

    [Theory]
    [InlineData(0.36)]
    [InlineData(0.5335)]
    [InlineData(0.79)]
    public void From_EndsTheShowBetweenThirtyAndFortySecondsOnAFullBar(double beat)
    {
        var score = IntroScore.From(Cues([0.95, 12.06], hit: 12.06, beat));

        Assert.Equal(0, (score.Beats.Count - 1) % 8);
        Assert.Equal(score.Beats[^1], score.Finale);
        Assert.InRange(score.Finale, 30, 37);
        Assert.InRange(score.Landing, 33, 40);
    }

    [Fact]
    public void From_WithoutMusic_RunsAShorterShow()
    {
        var score = IntroScore.From(null);

        Assert.Equal(5, score.Ignition, 0.001);
        Assert.NotEmpty(score.Buildup);
        Assert.InRange(score.Landing, 15, 17);
        AssertInOrder(score);
    }

    [Fact]
    public void From_MusicWithoutStrikes_RunsLikeSilence() =>
        Assert.Equal(IntroScore.From(null).Beats, IntroScore.From(new MusicCues([], null)).Beats);

    [Fact]
    public void From_KeepsTheOrderForAnyStrikes()
    {
        for (int seed = 0; seed < 200; seed++)
        {
            var random = new Random(seed);
            var strikes = Enumerable.Range(0, random.Next(1, 160)).Select(_ => random.NextDouble() * 45).Order().ToArray();
            double? hit = random.NextDouble() < 0.3 ? null : strikes[random.Next(strikes.Length)];
            double? beat = random.NextDouble() < 0.3 ? null : 0.35 + random.NextDouble() * 0.45;

            AssertInOrder(IntroScore.From(Cues(strikes, hit, beat)));
        }
    }

    private static MusicCues Cues(double[] strikes, double? hit, double? beat = null) =>
        new(strikes.Select(TimeSpan.FromSeconds).ToList(), hit is { } at ? TimeSpan.FromSeconds(at) : null)
        {
            Beat = beat is { } length ? TimeSpan.FromSeconds(length) : null,
        };

    private static void AssertInOrder(IntroScore score)
    {
        Assert.All(score.Buildup, strike => Assert.True(strike < score.Ignition));
        Assert.Equal(score.Ignition, score.Beats[0]);
        for (int i = 1; i < score.Beats.Count; i++) Assert.True(score.Beats[i] >= score.Beats[i - 1] + 0.2, $"Schlag {i}: {score.Beats[i]} nach {score.Beats[i - 1]}");
        Assert.All(score.Fills, strike => Assert.InRange(strike, score.Ignition, score.Finale));
        Assert.True(score.Finale < score.Takeoff && score.Takeoff < score.Landing);
    }

    private sealed class Within(double tolerance) : IEqualityComparer<double>
    {
        public bool Equals(double x, double y) => Math.Abs(x - y) <= tolerance;
        public int GetHashCode(double value) => 0;
    }
}
