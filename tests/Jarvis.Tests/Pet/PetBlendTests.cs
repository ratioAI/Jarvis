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

    /// <summary>Ein Bildpunkt vor einer Lichtkarte aus einem Bildpunkt; Reihenfolge Blau, Grün, Rot, Deckkraft.</summary>
    private static byte[] Relight(byte[] pixel, byte[] map, PetLight light)
    {
        var target = new byte[4];
        PetBlend.Relight(pixel, 1, 1, map, 1, 1, light, target);
        return target;
    }

    private static readonly byte[] FromTheFront = [0, 0, 0, 255], FromBehind = [0, 0, 255, 255], FromTheLeft = [0, 255, 0, 255];

    [Fact]
    public void Relight_InTheCalmLightOfTheRoom_ChangesNothing()
    {
        byte[] pixel = [40, 90, 200, 230], mixed = [60, 100, 80, 255];

        Assert.Equal(pixel, Relight(pixel, mixed, PetLight.Calm));
    }

    [Fact]
    public void Relight_WithoutAnyLight_IsBlackAndKeepsItsEdge() =>
        Assert.Equal([0, 0, 0, 128], Relight([64, 64, 64, 128], FromTheFront, default));

    [Fact]
    public void Relight_OnlyBrightensWhatFacesTheLight()
    {
        var light = new PetLight(Front: default, Behind: LightColor.White, Left: default, Near: default);

        Assert.Equal([200, 200, 200, 255], Relight([200, 200, 200, 255], FromBehind, light));
        Assert.Equal([0, 0, 0, 255], Relight([200, 200, 200, 255], FromTheLeft, light));
    }

    [Fact]
    public void Relight_TakesOnTheColorOfTheLamp()
    {
        var blue = new PetLight(default, default, Left: new LightColor(0, 0.25, 1), default);

        byte[] fur = Relight([200, 200, 200, 255], FromTheLeft, blue);

        Assert.Equal(200, fur[0]);
        // Ein Viertel des Lichts ist auf dem Bildschirm gut halb so hell.
        Assert.InRange(fur[1], 104, 110);
        Assert.Equal(0, fur[2]);
    }

    [Fact]
    public void Relight_NeverGetsBrighterThanItsEdgeAllows()
    {
        var glaring = new PetLight(new LightColor(4, 4, 4), default, default, default);

        Assert.Equal([128, 128, 128, 128], Relight([100, 100, 100, 128], FromTheFront, glaring));
    }

    [Fact]
    public void Relight_RunsSmoothlyBetweenThePointsOfTheMap()
    {
        // Links kommt das Licht von vorn, rechts von hinten; an ist nur das vordere.
        byte[] row = [.. Enumerable.Repeat((byte)200, 8 * 4)], map = [.. FromTheFront, .. FromBehind], target = new byte[row.Length];

        PetBlend.Relight(row, 8, 1, map, 2, 1, new PetLight(LightColor.White, default, default, default), target);

        byte[] reds = [.. target.Where((_, i) => i % 4 == 2)];
        Assert.Equal(200, reds[0]);
        Assert.Equal(0, reds[7]);
        Assert.Equal(reds.OrderDescending(), reds);
        Assert.InRange(reds[4], 60, 180);
    }

    [Fact]
    public void Relight_RejectsPicturesOfTheWrongSize()
    {
        Assert.Throws<ArgumentException>(() => PetBlend.Relight(new byte[4], 2, 1, FromTheFront, 1, 1, PetLight.Calm, new byte[8]));
        Assert.Throws<ArgumentException>(() => PetBlend.Relight(new byte[4], 1, 1, new byte[8], 1, 1, PetLight.Calm, new byte[4]));
    }

    [Fact]
    public void Mix_RejectsPicturesOfDifferentSize()
    {
        Assert.Throws<ArgumentException>(() => PetBlend.Mix(new byte[4], new byte[8], 0.5, new byte[4]));
        Assert.Throws<ArgumentException>(() => PetBlend.Mix(new byte[4], new byte[4], 0.5, new byte[8]));
    }
}
