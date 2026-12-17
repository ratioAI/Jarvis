using Jarvis.Core.Intro;

namespace Jarvis.Tests.Intro;

public class IntroTimelineTests
{
    private static readonly TimeSpan FrameStep = Ms(50);

    [Theory]
    [InlineData(2500, 9000)]
    [InlineData(0, 6500)]
    [InlineData(8000, 14500)]
    public void Ignition_FollowsFirstHit(int firstHitMs, int endMs)
    {
        var timeline = new IntroTimeline(new MusicCues([], Ms(firstHitMs)), reduceMotion: false);

        Assert.Equal(Ms(firstHitMs), timeline.Ignition);
        Assert.Equal(Ms(endMs), timeline.End);
    }

    [Fact]
    public void Ignition_FallsBackWithoutCuesOrWhenLate()
    {
        var withoutCues = new IntroTimeline(null, reduceMotion: false);
        var late = new IntroTimeline(new MusicCues([Ms(500), Ms(1000)], Ms(9000)), reduceMotion: false);

        Assert.Equal(Ms(1200), withoutCues.Ignition);
        Assert.Equal(Ms(1200), late.Ignition);
        // Ein zu später Einsatz macht auch die Schläge davor fraglich, deshalb laufen die Striche gleichmäßig.
        Assert.Equal(8, late.At(Ms(600)).CountInTotal);
        Assert.Equal(4, late.At(Ms(600)).CountInLit);
    }

    [Fact]
    public void CountIn_LightsOneTickPerBeat()
    {
        var timeline = new IntroTimeline(CountInCues(), reduceMotion: false);

        Assert.Equal(0, timeline.At(Ms(400)).CountInLit);
        Assert.Equal(2, timeline.At(Ms(1200)).CountInLit);
        Assert.Equal(4, timeline.At(Ms(1200)).CountInTotal);
        Assert.Equal(4, timeline.At(Ms(2500)).CountInLit);
        Assert.True(timeline.At(Ms(1200)).CoreGlow > timeline.At(Ms(400)).CoreGlow);
    }

    [Fact]
    public void CountIn_WithoutBeatsRunsEvenlyToIgnition()
    {
        var timeline = new IntroTimeline(new MusicCues([], Ms(2400)), reduceMotion: false);

        Assert.Equal(8, timeline.At(Ms(300)).CountInTotal);
        Assert.Equal(0, timeline.At(Ms(200)).CountInLit);
        Assert.Equal(1, timeline.At(Ms(300)).CountInLit);
        Assert.Equal(4, timeline.At(Ms(1200)).CountInLit);
        Assert.Equal(7, timeline.At(Ms(2399)).CountInLit);
        Assert.Equal(8, timeline.At(Ms(2400)).CountInLit);
    }

    [Fact]
    public void Phases_RunInOrder()
    {
        var timeline = new IntroTimeline(CountInCues(), reduceMotion: false);
        TimeSpan ignition = timeline.Ignition;

        Assert.Equal(0, timeline.At(ignition - Ms(1)).Flash);
        Assert.True(timeline.At(ignition + Ms(100)).Flash > 0);
        Assert.Equal(0, timeline.At(ignition + Ms(399)).GridDraw);
        Assert.True(timeline.At(ignition + Ms(1000)).GridDraw > 0);
        Assert.Equal(1, timeline.At(ignition + Ms(3500)).GridDraw);
        Assert.Equal(0, timeline.At(ignition + Ms(399)).SystemsReveal);
        Assert.Equal(1, timeline.At(ignition + Ms(3500)).SystemsReveal);
        Assert.Equal(0, timeline.At(ignition + Ms(3499)).NameReveal);
        Assert.Equal(1, timeline.At(ignition + Ms(5500)).NameReveal);
        Assert.Equal(1, timeline.At(ignition + Ms(5500)).GreetingOpacity);
        Assert.Equal(0, timeline.At(ignition + Ms(5499)).Exit);
        Assert.Equal(1, timeline.At(ignition + Ms(6500)).Exit);
        Assert.False(timeline.At(timeline.End - Ms(1)).IsFinished);
        Assert.True(timeline.At(timeline.End).IsFinished);
    }

    [Fact]
    public void RingTurn_SpinsUpAndKeepsTurning()
    {
        var timeline = new IntroTimeline(CountInCues(), reduceMotion: false);
        TimeSpan ignition = timeline.Ignition;

        Assert.Equal(0, timeline.At(ignition).RingTurn);
        double previous = 0;
        for (TimeSpan t = ignition + FrameStep; t <= timeline.End; t += FrameStep)
        {
            double turn = timeline.At(t).RingTurn;
            Assert.True(turn > previous);
            previous = turn;
        }

        // Im Anlauf dreht es schneller als danach, damit die Zündung sichtbar Schwung hat.
        double firstSecond = timeline.At(ignition + Ms(1000)).RingTurn;
        double secondSecond = timeline.At(ignition + Ms(2000)).RingTurn - firstSecond;
        Assert.True(firstSecond > secondSecond);
    }

    [Fact]
    public void Values_StayInRange()
    {
        var timelines = new[]
        {
            new IntroTimeline(CountInCues(), reduceMotion: false),
            new IntroTimeline(null, reduceMotion: false),
            new IntroTimeline(new MusicCues([], TimeSpan.Zero), reduceMotion: false),
            new IntroTimeline(CountInCues(), reduceMotion: true),
        };

        foreach (var timeline in timelines)
        {
            for (TimeSpan t = Ms(-1000); t <= timeline.End + Ms(2000); t += FrameStep)
            {
                var frame = timeline.At(t);
                Assert.InRange(frame.CountInLit, 0, frame.CountInTotal);
                Assert.True(frame.RingTurn >= 0);
                foreach (double value in ShareValues(frame)) Assert.InRange(value, 0, 1);
            }
        }
    }

    [Fact]
    public void Skip_EndsWithinAFewTenths()
    {
        var timeline = new IntroTimeline(CountInCues(), reduceMotion: false);

        timeline.SkipAt(Ms(3000));

        Assert.True(timeline.At(Ms(3100)).Exit > 0);
        Assert.False(timeline.At(Ms(3299)).IsFinished);
        Assert.True(timeline.At(Ms(3300)).IsFinished);
        Assert.Equal(Ms(3300), timeline.End);
    }

    [Fact]
    public void Skip_FreezesTheBuildUp()
    {
        var timeline = new IntroTimeline(CountInCues(), reduceMotion: false);

        timeline.SkipAt(Ms(3000));

        // Während des Ausblendens soll nichts Neues mehr einlaufen, sonst blitzt der halbe Aufbau noch auf.
        Assert.Equal(timeline.At(Ms(3000)).SystemsReveal, timeline.At(Ms(3200)).SystemsReveal);
        Assert.Equal(timeline.At(Ms(3000)).RingsDraw, timeline.At(Ms(3200)).RingsDraw);
    }

    [Fact]
    public void Skip_DuringExitKeepsExitGoingForward()
    {
        var timeline = new IntroTimeline(CountInCues(), reduceMotion: false);
        TimeSpan skip = timeline.Ignition + Ms(5800);
        double before = timeline.At(skip).Exit;

        timeline.SkipAt(skip);

        Assert.Equal(before, timeline.At(skip).Exit);
        Assert.True(timeline.At(skip + Ms(100)).Exit > before);
        Assert.Equal(skip + Ms(300), timeline.End);
    }

    [Fact]
    public void Skip_AfterNaturalEndChangesNothing()
    {
        var timeline = new IntroTimeline(CountInCues(), reduceMotion: false);
        TimeSpan end = timeline.End;

        timeline.SkipAt(end - Ms(100));

        Assert.Equal(end, timeline.End);
    }

    [Fact]
    public void ReduceMotion_IsShortAndStill()
    {
        var timeline = new IntroTimeline(CountInCues(), reduceMotion: true);

        Assert.True(timeline.End <= Ms(1800));
        Assert.Equal(1, timeline.At(Ms(100)).NameReveal);
        Assert.Equal(1, timeline.At(Ms(100)).GreetingOpacity);
        for (TimeSpan t = TimeSpan.Zero; t <= timeline.End + Ms(500); t += FrameStep)
        {
            Assert.Equal(0, timeline.At(t).RingTurn);
            Assert.Equal(0, timeline.At(t).Flash);
        }
        Assert.True(timeline.At(timeline.End).IsFinished);
    }

    private static MusicCues CountInCues() => new([Ms(500), Ms(1000), Ms(1500), Ms(2000)], Ms(2500));

    private static IEnumerable<double> ShareValues(IntroFrame frame) =>
    [
        frame.CoreGlow, frame.Flash, frame.RingsDraw, frame.GridDraw, frame.SystemsReveal, frame.NameReveal,
        frame.ScanLine, frame.GreetingOpacity, frame.Exit,
    ];

    private static TimeSpan Ms(int milliseconds) => TimeSpan.FromMilliseconds(milliseconds);
}
