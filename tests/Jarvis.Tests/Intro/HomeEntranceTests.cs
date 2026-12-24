using Jarvis.Core.Intro;

namespace Jarvis.Tests.Intro;

public class HomeEntranceTests
{
    [Fact]
    public void Reveal_StartsWithItsBeatAndEndsAtOne()
    {
        double start = 2 * HomeEntrance.BeatSeconds;

        Assert.Equal(0, HomeEntrance.ComputeReveal(start, beat: 2));
        Assert.InRange(HomeEntrance.ComputeReveal(start + 0.1, beat: 2), 0.1, 0.9);
        Assert.Equal(1, HomeEntrance.ComputeReveal(HomeEntrance.LengthSeconds, beat: 2));
    }

    [Fact]
    public void Reveal_TilesFollowOneAnother()
    {
        double at = 3 * HomeEntrance.BeatSeconds + 0.2;

        Assert.True(HomeEntrance.ComputeTileReveal(at, row: 0, index: 0) > HomeEntrance.ComputeTileReveal(at, row: 0, index: 1));
        Assert.True(HomeEntrance.ComputeTileReveal(at, row: 0, index: 0) > HomeEntrance.ComputeTileReveal(at, row: 1, index: 0));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 8)]
    [InlineData(7, 400)]
    public void Reveal_EverythingStandsAtTheEnd(int row, int index) =>
        Assert.Equal(1, HomeEntrance.ComputeTileReveal(HomeEntrance.LengthSeconds, row, index), 0.001);
}
