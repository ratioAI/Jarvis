using Jarvis.Core.Intro;
using Jarvis.Core.Pet;

namespace Jarvis.Tests.Pet;

public class PetOpeningTests
{
    private const int Fps = 12;
    private static readonly PetClip Sit = Loop(PetClips.Sit, 64);
    private static readonly PetClip Curl = Loop(PetClips.Curl, 44);
    private static readonly PetClip Startle = Move(PetClips.StartleCurl, 50, PetClips.Curl, PetClips.Lie);
    private static readonly PetClip SitUp = Move(PetClips.SitUp, 32, PetClips.Lie, PetClips.Sit);
    private static readonly PetClip[] All =
    [
        Sit, Curl, Startle, SitUp, Loop(PetClips.Lie, 36), Loop(PetClips.Stand, 36),
        new(PetClips.LookUp, 12, false, 7, PetClips.Sit, PetClips.Sit),
        Move(PetClips.TurnLeft, 30, PetClips.Sit, PetClips.Sit), Move(PetClips.TurnRight, 30, PetClips.Sit, PetClips.Sit),
        Move(PetClips.StandUp, 27, PetClips.Sit, PetClips.Stand), Move(PetClips.LookAround, 81, PetClips.Stand, PetClips.Stand), Move(PetClips.Arch, 40, PetClips.Stand, PetClips.Stand),
        Move(PetClips.Circle, 67, PetClips.Stand, PetClips.Stand), Move(PetClips.Lower, 41, PetClips.Stand, PetClips.Lie),
        Move(PetClips.LieDown, 112, PetClips.Sit, PetClips.Lie),
    ];
    /// <summary>Wie bei dem Lied, für das der Ablauf gebaut ist: Einsatz bei 12 s, danach gut 21 s bis zum Ausklang.</summary>
    private static readonly IntroScore Score = IntroScore.From(
        new MusicCues([Seconds(0.95), Seconds(12.06)], Seconds(12.06)) { Beat = Seconds(0.5335) });
    private static readonly IntroScore Silent = IntroScore.From(null);

    [Fact]
    public void Opening_SleepsUntilTheLightsWakeIt()
    {
        var opening = Create(Score, All);

        Assert.Equal(PetClips.Curl, ClipAt(opening, 0));
        Assert.Equal(PetClips.Curl, ClipAt(opening, Score.Ignition - 0.05));
        Assert.Equal(new PetFrame(PetClips.StartleCurl, 1), opening.At(Seconds(Score.Ignition + 0.01))!.Value.Frame);
    }

    [Fact]
    public void Opening_GetsUpLooksAroundAndLiesDownAgain()
    {
        var clips = Play(Create(Score, All), Score).Select(frame => frame.Clip).ToList();

        Assert.Equal(
            [PetClips.StartleCurl, PetClips.SitUp, PetClips.StandUp, PetClips.LookAround, PetClips.Arch, PetClips.Stand, PetClips.Circle, PetClips.Lower],
            clips.Where((clip, i) => i == 0 || clips[i - 1] != clip));
        Assert.Equal(PetClips.Lie, Create(Score, All).EndPose);
    }

    [Fact]
    public void Opening_LiesDownWhenTheMusicFades()
    {
        var opening = Create(Score, All);

        Assert.Equal(PetClips.Stand, ClipAt(opening, Score.Finale - 0.1));
        Assert.Equal(PetClips.Circle, ClipAt(opening, Score.Finale + 0.1));
        Assert.Null(opening.At(Seconds(Score.Finale + (67 + 41 + 1.0) / Fps)));
    }

    [Fact]
    public void Opening_WithoutMusic_LooksAroundBeforeItLiesDown()
    {
        var clips = Play(Create(Silent, All), Silent).Select(frame => frame.Clip).ToList();

        Assert.Equal(
            [PetClips.StartleCurl, PetClips.SitUp, PetClips.StandUp, PetClips.LookAround, PetClips.Circle, PetClips.Lower],
            clips.Where((clip, i) => i == 0 || clips[i - 1] != clip));
    }

    [Fact]
    public void Opening_PlaysEveryMovementAtItsOwnSpeed()
    {
        // Nur das reglose Horchen fällt weg; jedes andere Bild steht so lange wie in der Folge selbst.
        var seen = Play(Create(Score, All), Score);

        foreach (var clip in All.Where(clip => !clip.Loop && clip.Hold is null && clip.Name is not (PetClips.StartleCurl or PetClips.LieDown or PetClips.TurnLeft or PetClips.TurnRight)))
            Assert.Equal(Enumerable.Range(1, clip.Frames), seen.Where(frame => frame.Clip == clip.Name).Select(frame => frame.Number));
        var startle = seen.Where(frame => frame.Clip == PetClips.StartleCurl).Select(frame => frame.Number).ToList();
        Assert.Equal([1, 2, 3, 4, 5], startle.Take(5));
        Assert.Equal(Enumerable.Range(21, 30), startle.Skip(5));
    }

    [Fact]
    public void Opening_BlendsWhereTwoPicturesDoNotFollowEachOther()
    {
        var opening = Create(Score, All);

        var first = opening.At(Seconds(Score.Ignition + 0.01))!.Value;
        Assert.Equal(PetClips.Curl, first.Under!.Value.Clip);
        Assert.InRange(first.Mix, 0.01, 0.99);
        Assert.Null(opening.At(Seconds(Score.Ignition + 4.5 / Fps))!.Value.Under);
        // Das Stehen endet mitten in seiner Schleife, sobald die Musik ausklingt.
        Assert.Equal(PetClips.Stand, opening.At(Seconds(Score.Finale + 0.1))!.Value.Under!.Value.Clip);
    }

    [Fact]
    public void Opening_MovesFromPictureToPicture_ButNotAcrossACut()
    {
        var opening = Create(Score, [.. All.Select(clip => clip with { Motion = [.. Enumerable.Repeat(1.0, clip.Frames)] })]);

        var asleep = opening.At(Seconds(2.25 / Fps))!.Value;
        Assert.Equal((new PetFrame(PetClips.Curl, 3), new PetFrame(PetClips.Curl, 4)), (asleep.Frame, asleep.Next!.Value));
        Assert.Equal(0.25, asleep.Progress, 0.001);
        var waking = opening.At(Seconds(Score.Ignition + 1.5 / Fps))!.Value;
        Assert.Equal((new PetFrame(PetClips.StartleCurl, 2), new PetFrame(PetClips.StartleCurl, 3)), (waking.Frame, waking.Next!.Value));
        Assert.Equal(0.5, waking.Progress, 0.001);
        // Nach dem fünften Bild springt es ans Ende des Horchens; dorthin führt keine Bewegung.
        Assert.Null(opening.At(Seconds(Score.Ignition + 4.5 / Fps))!.Value.Next);
        Assert.Null(opening.At(Seconds(Score.Ignition - 0.01))!.Value.Next);
    }

    [Fact]
    public void Opening_KnowsWhatComesNext()
    {
        var next = Create(Score, All).Upcoming(Seconds(Score.Ignition - 1.5 / Fps), 6);

        Assert.Equal(6, next.Count);
        Assert.Contains(new PetFrame(PetClips.StartleCurl, 1), next);
        Assert.Contains(new PetFrame(PetClips.StartleCurl, 3), next);
    }

    [Fact]
    public void Opening_WithoutStandingClips_LiesDownFromSitting()
    {
        var opening = Create(Score, [.. All.Where(clip => clip.Name != PetClips.Circle)]);

        Assert.Equal(PetClips.Sit, ClipAt(opening, Score.Finale - 0.1));
        Assert.Equal(PetClips.LieDown, ClipAt(opening, Score.Finale + 0.1));
        Assert.Equal(PetClips.Lie, opening.EndPose);
    }

    [Fact]
    public void Opening_WithoutAWayDown_SitsUntilTheLanding()
    {
        var opening = Create(Score, Sit, Curl, Startle, SitUp);

        Assert.Equal(PetClips.Sit, ClipAt(opening, Score.Finale - 0.1));
        Assert.Equal(PetClips.Sit, ClipAt(opening, Score.Landing - 0.05));
        Assert.Null(opening.At(Seconds(Score.Landing + 1.0 / Fps)));
        Assert.Equal(PetClips.Sit, opening.EndPose);
    }

    [Fact]
    public void Opening_WhenItIsDownBeforeTheLanding_KeepsLying()
    {
        var opening = Create(Score, Sit, Curl, Startle, SitUp, Loop(PetClips.Lie, 36), Move(PetClips.LieDown, 12, PetClips.Sit, PetClips.Lie));

        Assert.Equal(PetClips.LieDown, ClipAt(opening, Score.Finale + 0.5));
        Assert.Equal(PetClips.Lie, ClipAt(opening, Score.Finale + 1.5));
        Assert.Equal(PetClips.Lie, ClipAt(opening, Score.Landing - 0.05));
    }

    [Fact]
    public void Opening_WithoutTheWakingClips_SitsUntilTheLanding()
    {
        var opening = Create(Score, Sit, Curl);

        Assert.Equal(PetClips.Sit, ClipAt(opening, 0));
        Assert.Equal(PetClips.Sit, ClipAt(opening, Score.Landing - 0.05));
        Assert.Null(opening.At(Seconds(Score.Landing + 0.05)));
    }

    /// <summary>Ein Bild, das hier fehlt, käme beim Start erst von der Festplatte, wenn es schon zu sehen sein soll.</summary>
    [Theory]
    [InlineData("")]
    [InlineData(PetClips.Circle)]
    [InlineData(PetClips.LieDown)]
    [InlineData(PetClips.Arch)]
    [InlineData(PetClips.StartleCurl)]
    public void FindFrames_KnowsEveryPictureOfEveryOpening(string missing)
    {
        var clips = All.Where(clip => clip.Name != missing).ToArray();
        var known = PetOpening.FindFrames(new PetManifest(Fps, 1040, 760, 723, 599, clips)).ToHashSet();

        foreach (var score in new[] { Score, Silent })
        {
            var opening = Create(score, clips);
            for (double at = 0; opening.At(Seconds(at)) is { } picture; at += 0.5 / Fps)
                Assert.Superset(new HashSet<PetFrame>([picture.Frame, picture.Under ?? picture.Frame, picture.Next ?? picture.Frame]), known);
            Assert.Contains(new PetFrame(opening.EndPose, 1), known);
        }
    }

    [Fact]
    public void FindFrames_LeavesOutWhatTheOpeningNeverShows()
    {
        var clips = PetOpening.FindFrames(new PetManifest(Fps, 1040, 760, 723, 599, All)).Select(frame => frame.Clip).Distinct().ToList();

        Assert.DoesNotContain(PetClips.LieDown, clips);
        Assert.DoesNotContain(PetClips.TurnLeft, clips);
        Assert.DoesNotContain(PetClips.Sit, clips);
    }

    private static List<PetFrame> Play(PetOpening opening, IntroScore score)
    {
        var seen = new List<PetFrame>();
        for (int i = 0; opening.At(Seconds(score.Ignition + (i + 0.5) / Fps)) is { } picture; i++) seen.Add(picture.Frame);
        return seen;
    }

    private static string ClipAt(PetOpening opening, double seconds) => opening.At(Seconds(seconds))!.Value.Frame.Clip;

    private static PetOpening Create(IntroScore score, params PetClip[] clips) => new(new PetManifest(Fps, 1040, 760, 723, 599, clips), score);

    private static PetClip Loop(string name, int frames) => new(name, frames, true, null, name, name);

    private static PetClip Move(string name, int frames, string from, string to) => new(name, frames, false, null, from, to);

    private static TimeSpan Seconds(double value) => TimeSpan.FromSeconds(value);
}
