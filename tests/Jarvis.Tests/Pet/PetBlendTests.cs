using Jarvis.Core.Pet;

namespace Jarvis.Tests.Pet;

public sealed class PetBlendTests
{
    [Fact]
    public void Mix_AtTheEnds_IsTheUnderOrTheTopPicture()
    {
        byte[] under = [10, 20, 30, 40], top = [200, 150, 100, 250], target = new byte[4];
        PetBlend.Mix(under, top, 0, target);
        Assert.Equal(under, target);
        PetBlend.Mix(under, top, 1, target);
        Assert.Equal(top, target);
    }

    [Fact]
    public void Mix_OfTwoHalfTransparentFurEdges_StaysHalfTransparent()
    {
        // Zwei Ebenen übereinander ergäben hier eine Deckkraft von 160 statt 128: Der Fellrand würde beim Überblenden dichter.
        byte[] edge = [64, 64, 64, 128], target = new byte[4];
        PetBlend.Mix(edge, edge, 0.5, target);
        Assert.Equal(edge, target);
    }

    [Theory]
    [InlineData(0.25, 50, 25)]
    [InlineData(0.5, 100, 50)]
    [InlineData(0.75, 150, 75)]
    public void Mix_MovesEveryChannelInAStraightLine(double mix, byte colour, byte alpha)
    {
        byte[] under = [0, 0, 0, 0], top = [200, 200, 200, 100], target = new byte[4];
        PetBlend.Mix(under, top, mix, target);
        Assert.Equal([colour, colour, colour, alpha], target);
    }

    [Fact]
    public void Mix_RejectsPicturesOfDifferentSize()
    {
        Assert.Throws<ArgumentException>(() => PetBlend.Mix(new byte[4], new byte[8], 0.5, new byte[4]));
        Assert.Throws<ArgumentException>(() => PetBlend.Mix(new byte[4], new byte[4], 0.5, new byte[8]));
    }
}
