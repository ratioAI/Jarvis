using Jarvis.Core.Intro;

namespace Jarvis.Tests.Intro;

public sealed class VolumeRampTests
{
    private const int SampleRate = 10;

    [Fact]
    public void Apply_WithoutAChange_KeepsItsLevel() =>
        Assert.Equal([0.5f, 0.5f, 0.5f], Play(new VolumeRamp(SampleRate, 1, level: 0.5), 3));

    [Fact]
    public void MoveTo_GetsThereEvenly_AndStaysThere()
    {
        var ramp = new VolumeRamp(SampleRate, 1);
        ramp.MoveTo(0.2, TimeSpan.FromSeconds(0.4));
        AssertClose([0.8f, 0.6f, 0.4f, 0.2f, 0.2f, 0.2f], Play(ramp, 6));
    }

    [Fact]
    public void MoveTo_WhileStillMoving_GoesOnFromWhereItIs()
    {
        var ramp = new VolumeRamp(SampleRate, 1);
        ramp.MoveTo(0, TimeSpan.FromSeconds(1));
        AssertClose([0.9f, 0.8f], Play(ramp, 2));
        ramp.MoveTo(1, TimeSpan.FromSeconds(0.2));
        AssertClose([0.9f, 1, 1], Play(ramp, 3));
    }

    [Fact]
    public void Apply_ChangesAllChannelsOfAMomentAlike()
    {
        var ramp = new VolumeRamp(SampleRate, 2);
        ramp.MoveTo(0, TimeSpan.FromSeconds(0.2));
        float[] samples = [1, -1, 1, -1];
        ramp.Apply(samples);
        AssertClose([0.5f, -0.5f, 0, 0], samples);
    }

    [Fact]
    public void MoveTo_WithoutTime_IsThereAtOnce()
    {
        var ramp = new VolumeRamp(SampleRate, 1);
        ramp.MoveTo(0.3, TimeSpan.Zero);
        AssertClose([0.3f, 0.3f], Play(ramp, 2));
    }

    private static float[] Play(VolumeRamp ramp, int count)
    {
        float[] samples = [.. Enumerable.Repeat(1f, count)];
        ramp.Apply(samples);
        return samples;
    }

    private static void AssertClose(float[] expected, float[] actual)
    {
        Assert.Equal(expected.Length, actual.Length);
        for (int i = 0; i < expected.Length; i++) Assert.Equal(expected[i], actual[i], 0.0001f);
    }
}
