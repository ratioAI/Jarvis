using Jarvis.Core.Pet;
using Jarvis.Core.Intro;

namespace Jarvis.Tests.Intro;

public class IntroTimelineTests
{
    private static readonly IntroScore Score = IntroScore.From(new MusicCues(
        [.. new[] { 0.95, 1.27, 1.79, 4.05, 5.32, 9.62, 11, 11.55 }.Concat(Enumerable.Range(0, 60).Select(i => 12.06 + i * 0.5335)).Select(TimeSpan.FromSeconds)],
        TimeSpan.FromSeconds(12.06)) { Beat = TimeSpan.FromSeconds(0.53) });

    [Fact]
    public void Frame_StartsInTheDarkRoom()
    {
        var frame = FrameAt(0);

        Assert.All(frame.Lights, level => Assert.Equal(0, level));
        Assert.Equal(0, frame.RoomLight);
        Assert.Equal(0, frame.Settled);
        Assert.Equal(0, frame.Flight);
    }

    [Fact]
    public void Frame_LightsRoomAndPetWithTheIgnition()
    {
        Assert.Equal(0, FrameAt(Score.Ignition - 0.01).RoomLight);
        var lit = FrameAt(Score.Ignition + 0.15);

        Assert.True(lit.RoomLight > 0.6);
        Assert.InRange(Brightness(lit.PetLight.Front), 0.7, 1);
    }

    [Fact]
    public void Frame_KeepsThePetInTheShadowUntilTheIgnition()
    {
        var buildup = Enumerable.Range(0, 1206).Select(i => FrameAt(i * 0.01)).ToList();

        Assert.Contains(buildup, frame => frame.Lights.Max() > 0.9);
        Assert.All(buildup, frame => Assert.InRange(Brightness(frame.PetLight.Front), 0.0001, 0.002));
        // Ein Hauch von den Lichterketten zeichnet seinen Umriss, zu erkennen gibt er ihn nicht.
        Assert.All(buildup, frame => Assert.InRange(BrightestSide(frame.PetLight), 0, 0.06));
        Assert.Contains(buildup, frame => BrightestSide(frame.PetLight) > 0.02);
    }

    [Fact]
    public void Frame_LetsTheLightsPlayOnThePetAfterTheIgnition()
    {
        var show = Enumerable.Range(0, 200).Select(i => FrameAt(Score.Ignition + 3 + i * 0.05).PetLight).ToList();

        Assert.True(show.Min(light => Brightness(light.Front)) > 0.3);
        foreach (var side in new Func<PetLight, LightColor>[] { light => light.Behind, light => light.Left, light => light.Near })
            Assert.True(show.Max(light => Brightness(side(light))) > show.Min(light => Brightness(side(light))) + 0.4);
        Assert.Contains(show, light => light.Left.Blue > 2 * light.Left.Red);
        Assert.Contains(show, light => light.Left.Red > 1.4 * light.Left.Blue);
    }

    private static double Brightness(LightColor color) => (color.Red + color.Green + color.Blue) / 3;

    private static double BrightestSide(PetLight light) => new[] { light.Behind, light.Left, light.Near }.Max(Brightness);

    [Fact]
    public void Frame_KeepsTheRoomLitUntilTheFinale()
    {
        for (double at = Score.Ignition + 0.1; at < Score.Finale; at += 0.1) Assert.InRange(FrameAt(at).RoomLight, 0.35, 1);
    }

    [Fact]
    public void Frame_SettlesAfterTheFinaleAndThenFliesHome()
    {
        Assert.Equal(0, FrameAt(Score.Finale).Settled);
        Assert.Equal(0, FrameAt(Score.Takeoff).Flight);
        var landed = FrameAt(Score.Landing);
        Assert.Equal(1, landed.Settled);
        Assert.Equal(1, landed.Flight);
        Assert.Equal(PetLight.Calm, landed.PetLight);
        Assert.True(landed.IsFinished);
        Assert.False(FrameAt(Score.Landing - 0.01).IsFinished);
    }

    [Fact]
    public void Frame_KeepsEveryShareBetweenZeroAndOne()
    {
        foreach (var score in new[] { Score, IntroScore.From(null) })
        {
            var timeline = new IntroTimeline(score);
            for (double at = 0; at < score.Landing + 3; at += 0.013)
            {
                var frame = timeline.ComputeFrame(TimeSpan.FromSeconds(at));
                double[] shares = [frame.Curtain, frame.Flight, frame.RoomLight, frame.Settled, .. frame.Lights];
                Assert.All(shares, share => Assert.InRange(share, 0, 1));
            }
        }
    }

    [Fact]
    public void Skip_CutsToTheHomeScreenBehindAClosedCurtain()
    {
        var timeline = new IntroTimeline(Score);
        var pressed = TimeSpan.FromSeconds(3);

        Assert.True(timeline.SkipAt(pressed));

        Assert.False(timeline.HasLandedAt(pressed));
        Assert.Equal(0, timeline.ComputeFrame(pressed).Curtain);
        var cut = pressed + IntroTimeline.CurtainClose;
        Assert.True(timeline.HasLandedAt(cut));
        var behind = timeline.ComputeFrame(cut);
        Assert.Equal(1, behind.Curtain);
        Assert.Equal(1, behind.Flight);
        Assert.Equal(1, behind.Settled);
        Assert.False(behind.IsFinished);
        var open = timeline.ComputeFrame(timeline.End);
        Assert.Equal(0, open.Curtain);
        Assert.True(open.IsFinished);
        Assert.True(timeline.End - pressed <= TimeSpan.FromMilliseconds(500));
    }

    [Fact]
    public void Skip_DuringTheFlight_ChangesNothing()
    {
        var timeline = new IntroTimeline(Score);

        Assert.False(timeline.SkipAt(TimeSpan.FromSeconds(Score.Takeoff + 0.1)));

        Assert.Equal(TimeSpan.FromSeconds(Score.Landing), timeline.End);
        Assert.Equal(0, timeline.ComputeFrame(TimeSpan.FromSeconds(Score.Takeoff + 0.2)).Curtain);
    }

    private static IntroFrame FrameAt(double seconds) =>
        new IntroTimeline(Score).ComputeFrame(TimeSpan.FromSeconds(seconds));
}
