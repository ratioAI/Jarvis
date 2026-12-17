using Jarvis.Core.Intro;

namespace Jarvis.Tests.Intro;

public class IntroTimelineTests
{
    private static readonly TimeSpan FrameStep = Milliseconds(50);

    [Theory]
    [InlineData(2500, 9000)]
    [InlineData(0, 6500)]
    [InlineData(8000, 14500)]
    public void Ignition_FollowsFirstHit(int firstHitMilliseconds, int endMilliseconds)
    {
        var timeline = new IntroTimeline(new MusicCues([], Milliseconds(firstHitMilliseconds)), isMotionReduced: false);

        Assert.Equal(Milliseconds(firstHitMilliseconds), timeline.Ignition);
        Assert.Equal(Milliseconds(endMilliseconds), timeline.End);
    }

    [Fact]
    public void Ignition_FallsBackWithoutCuesOrWhenLate()
    {
        var withoutCues = new IntroTimeline(null, isMotionReduced: false);
        var late = new IntroTimeline(new MusicCues([Milliseconds(500), Milliseconds(1000)], Milliseconds(9000)), isMotionReduced: false);

        Assert.Equal(Milliseconds(1200), withoutCues.Ignition);
        Assert.Equal(Milliseconds(1200), late.Ignition);
        // Ein zu später Einsatz macht auch die Schläge davor fraglich, deshalb laufen die Striche gleichmäßig.
        Assert.Equal(8, late.ComputeFrame(Milliseconds(600)).CountInTotal);
        Assert.Equal(4, late.ComputeFrame(Milliseconds(600)).CountInLit);
    }

    [Fact]
    public void CountIn_LightsOneTickPerBeat()
    {
        var timeline = new IntroTimeline(CountInCues(), isMotionReduced: false);

        Assert.Equal(0, timeline.ComputeFrame(Milliseconds(400)).CountInLit);
        Assert.Equal(2, timeline.ComputeFrame(Milliseconds(1200)).CountInLit);
        Assert.Equal(4, timeline.ComputeFrame(Milliseconds(1200)).CountInTotal);
        Assert.Equal(4, timeline.ComputeFrame(Milliseconds(2500)).CountInLit);
        Assert.True(timeline.ComputeFrame(Milliseconds(1200)).CoreGlow > timeline.ComputeFrame(Milliseconds(400)).CoreGlow);
    }

    [Fact]
    public void CountIn_WithoutBeatsRunsEvenlyToIgnition()
    {
        var timeline = new IntroTimeline(new MusicCues([], Milliseconds(2400)), isMotionReduced: false);

        Assert.Equal(8, timeline.ComputeFrame(Milliseconds(300)).CountInTotal);
        Assert.Equal(0, timeline.ComputeFrame(Milliseconds(200)).CountInLit);
        Assert.Equal(1, timeline.ComputeFrame(Milliseconds(300)).CountInLit);
        Assert.Equal(4, timeline.ComputeFrame(Milliseconds(1200)).CountInLit);
        Assert.Equal(7, timeline.ComputeFrame(Milliseconds(2399)).CountInLit);
        Assert.Equal(8, timeline.ComputeFrame(Milliseconds(2400)).CountInLit);
    }

    [Fact]
    public void Phases_RunInOrder()
    {
        var timeline = new IntroTimeline(CountInCues(), isMotionReduced: false);
        TimeSpan ignition = timeline.Ignition;

        Assert.Equal(0, timeline.ComputeFrame(ignition - Milliseconds(1)).Flash);
        Assert.True(timeline.ComputeFrame(ignition + Milliseconds(100)).Flash > 0);
        Assert.Equal(0, timeline.ComputeFrame(ignition + Milliseconds(399)).GridDraw);
        Assert.True(timeline.ComputeFrame(ignition + Milliseconds(1000)).GridDraw > 0);
        Assert.Equal(1, timeline.ComputeFrame(ignition + Milliseconds(3500)).GridDraw);
        Assert.Equal(0, timeline.ComputeFrame(ignition + Milliseconds(399)).SystemsReveal);
        Assert.Equal(1, timeline.ComputeFrame(ignition + Milliseconds(3500)).SystemsReveal);
        Assert.Equal(0, timeline.ComputeFrame(ignition + Milliseconds(3499)).NameReveal);
        Assert.Equal(1, timeline.ComputeFrame(ignition + Milliseconds(5500)).NameReveal);
        Assert.Equal(1, timeline.ComputeFrame(ignition + Milliseconds(5500)).GreetingOpacity);
        Assert.Equal(0, timeline.ComputeFrame(ignition + Milliseconds(5499)).Exit);
        Assert.Equal(1, timeline.ComputeFrame(ignition + Milliseconds(6500)).Exit);
        Assert.False(timeline.ComputeFrame(timeline.End - Milliseconds(1)).IsFinished);
        Assert.True(timeline.ComputeFrame(timeline.End).IsFinished);
    }

    [Fact]
    public void RingTurn_SpinsUpAndKeepsTurning()
    {
        var timeline = new IntroTimeline(CountInCues(), isMotionReduced: false);
        TimeSpan ignition = timeline.Ignition;

        Assert.Equal(0, timeline.ComputeFrame(ignition).RingTurn);
        double previous = 0;
        for (TimeSpan time = ignition + FrameStep; time <= timeline.End; time += FrameStep)
        {
            double turn = timeline.ComputeFrame(time).RingTurn;
            Assert.True(turn > previous);
            previous = turn;
        }

        // Im Anlauf dreht es schneller als danach, damit die Zündung sichtbar Schwung hat.
        double firstSecond = timeline.ComputeFrame(ignition + Milliseconds(1000)).RingTurn;
        double secondSecond = timeline.ComputeFrame(ignition + Milliseconds(2000)).RingTurn - firstSecond;
        Assert.True(firstSecond > secondSecond);
    }

    [Fact]
    public void Values_StayInRange()
    {
        var timelines = new[]
        {
            new IntroTimeline(CountInCues(), isMotionReduced: false),
            new IntroTimeline(null, isMotionReduced: false),
            new IntroTimeline(new MusicCues([], TimeSpan.Zero), isMotionReduced: false),
            new IntroTimeline(CountInCues(), isMotionReduced: true),
        };

        foreach (var timeline in timelines)
        {
            for (TimeSpan time = Milliseconds(-1000); time <= timeline.End + Milliseconds(2000); time += FrameStep)
            {
                var frame = timeline.ComputeFrame(time);
                Assert.InRange(frame.CountInLit, 0, frame.CountInTotal);
                Assert.True(frame.RingTurn >= 0);
                foreach (double value in ShareValues(frame)) Assert.InRange(value, 0, 1);
            }
        }
    }

    [Fact]
    public void Skip_EndsWithinAFewTenths()
    {
        var timeline = new IntroTimeline(CountInCues(), isMotionReduced: false);

        timeline.SkipAt(Milliseconds(3000));

        Assert.True(timeline.ComputeFrame(Milliseconds(3100)).Exit > 0);
        Assert.False(timeline.ComputeFrame(Milliseconds(3299)).IsFinished);
        Assert.True(timeline.ComputeFrame(Milliseconds(3300)).IsFinished);
        Assert.Equal(Milliseconds(3300), timeline.End);
    }

    [Fact]
    public void Skip_FreezesTheBuildUp()
    {
        var timeline = new IntroTimeline(CountInCues(), isMotionReduced: false);

        timeline.SkipAt(Milliseconds(3000));

        // Während des Ausblendens soll nichts Neues mehr einlaufen, sonst blitzt der halbe Aufbau noch auf.
        Assert.Equal(timeline.ComputeFrame(Milliseconds(3000)).SystemsReveal, timeline.ComputeFrame(Milliseconds(3200)).SystemsReveal);
        Assert.Equal(timeline.ComputeFrame(Milliseconds(3000)).RingsDraw, timeline.ComputeFrame(Milliseconds(3200)).RingsDraw);
    }

    [Fact]
    public void Skip_DuringExitKeepsExitGoingForward()
    {
        var timeline = new IntroTimeline(CountInCues(), isMotionReduced: false);
        TimeSpan skip = timeline.Ignition + Milliseconds(5800);
        double before = timeline.ComputeFrame(skip).Exit;

        timeline.SkipAt(skip);

        Assert.Equal(before, timeline.ComputeFrame(skip).Exit);
        Assert.True(timeline.ComputeFrame(skip + Milliseconds(100)).Exit > before);
        Assert.Equal(skip + Milliseconds(300), timeline.End);
    }

    [Fact]
    public void Skip_AfterNaturalEndChangesNothing()
    {
        var timeline = new IntroTimeline(CountInCues(), isMotionReduced: false);
        TimeSpan end = timeline.End;

        timeline.SkipAt(end - Milliseconds(100));

        Assert.Equal(end, timeline.End);
    }

    [Fact]
    public void ReduceMotion_IsShortAndStill()
    {
        var timeline = new IntroTimeline(CountInCues(), isMotionReduced: true);

        Assert.True(timeline.End <= Milliseconds(1800));
        Assert.Equal(1, timeline.ComputeFrame(Milliseconds(100)).NameReveal);
        Assert.Equal(1, timeline.ComputeFrame(Milliseconds(100)).GreetingOpacity);
        for (TimeSpan time = TimeSpan.Zero; time <= timeline.End + Milliseconds(500); time += FrameStep)
        {
            Assert.Equal(0, timeline.ComputeFrame(time).RingTurn);
            Assert.Equal(0, timeline.ComputeFrame(time).Flash);
        }
        Assert.True(timeline.ComputeFrame(timeline.End).IsFinished);
    }

    private static MusicCues CountInCues() => new([Milliseconds(500), Milliseconds(1000), Milliseconds(1500), Milliseconds(2000)], Milliseconds(2500));

    private static IEnumerable<double> ShareValues(IntroFrame frame) =>
    [
        frame.CoreGlow, frame.Flash, frame.RingsDraw, frame.GridDraw, frame.SystemsReveal, frame.NameReveal,
        frame.ScanLine, frame.GreetingOpacity, frame.Exit,
    ];

    private static TimeSpan Milliseconds(int milliseconds) => TimeSpan.FromMilliseconds(milliseconds);
}
