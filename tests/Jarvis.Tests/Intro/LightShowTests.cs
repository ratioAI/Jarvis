using Jarvis.Core.Intro;

namespace Jarvis.Tests.Intro;

public class LightShowTests
{
    private static readonly LightCircuit[] Circuits = Enum.GetValues<LightCircuit>();
    /// <summary>Ein Schlag je halbe Sekunde ab dem Einsatz bei 10 s; davor sechs einzelne Anschläge mit einer langen Pause.</summary>
    private static readonly IntroScore Score = IntroScore.From(new MusicCues(
        [.. new[] { 1, 1.5, 2, 2.5, 3, 7 }.Concat(Enumerable.Range(0, 60).Select(i => 10 + i * 0.5)).Select(TimeSpan.FromSeconds)],
        TimeSpan.FromSeconds(10)) { Beat = TimeSpan.FromSeconds(0.5) });
    private static readonly LightShow Show = new(Score);

    [Fact]
    public void Show_StartsInTheDark() => Assert.All(Circuits, circuit => Assert.Equal(0, Level(circuit, 0.99)));

    [Fact]
    public void Buildup_LightsAnotherCircuitWithEveryStrike()
    {
        var first = LitAt(1.1);
        var second = LitAt(1.6);

        Assert.Single(first);
        Assert.Single(second);
        Assert.NotEqual(first, second);
        Assert.Equal(5, new[] { 1.1, 1.6, 2.1, 2.6, 3.1 }.SelectMany(LitAt).Distinct().Count());
    }

    [Fact]
    public void Buildup_GoesDarkInALongPause() => Assert.All(Circuits, circuit => Assert.True(Level(circuit, 5) < 0.01));

    [Fact]
    public void Ignition_LightsEverything() => Assert.Equal(Circuits.Length, LitAt(Score.Ignition + 0.05).Count);

    [Fact]
    public void Beats_SwitchCircuitsOnAndOff()
    {
        for (int beat = 1; beat < Score.Beats.Count - 2; beat++)
        {
            var now = LitAt(Score.Beats[beat] + 0.2);
            var next = LitAt(Score.Beats[beat + 1] + 0.2);

            Assert.InRange(now.Count, 1, Circuits.Length - 1);
            Assert.NotEqual(now, next);
        }
    }

    [Fact]
    public void Beats_UseEveryCircuit()
    {
        var used = Score.Beats.Skip(1).SkipLast(1).SelectMany(beat => LitAt(beat + 0.2)).Distinct();

        Assert.Equal(Circuits.Length, used.Count());
    }

    [Fact]
    public void Finale_LightsEverythingAndNeverSwitchesAgain()
    {
        for (double at = Score.Finale + 0.05; at < Score.Landing + 10; at += 0.05)
            Assert.All(Circuits, circuit => Assert.Equal(1, Level(circuit, at), 0.001));
    }

    private static double Level(LightCircuit circuit, double at) => Show.ComputeLevels(at)[(int)circuit];

    private static List<LightCircuit> LitAt(double at) => [.. Circuits.Where(circuit => Level(circuit, at) > 0.6)];
}
