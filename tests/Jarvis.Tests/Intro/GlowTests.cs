using Jarvis.Core.Intro;

namespace Jarvis.Tests.Intro;

public class GlowTests
{
    [Fact]
    public void FromPhoto_MakesBlackTransparentAndKeepsLight()
    {
        // Je vier Byte: Blau, Grün, Rot, Alpha.
        byte[] pixels = [0, 0, 0, 255, 255, 255, 255, 255, 10, 60, 200, 255];

        Glow.FromPhoto(pixels);

        Assert.Equal([0, 0, 0, 0], pixels[..4]);
        Assert.Equal([255, 255, 255, 255], pixels[4..8]);
        Assert.Equal(200, pixels[11]);
    }

    [Fact]
    public void FromPhoto_NeverLeavesAColorBrighterThanItsAlpha()
    {
        // Sonst wäre es kein gültiges vormultipliziertes Bild, und WPF zeichnete die Stelle falsch.
        var pixels = new byte[4 * 1000];
        new Random(1).NextBytes(pixels);

        Glow.FromPhoto(pixels);

        for (int i = 0; i < pixels.Length; i += 4) Assert.True(Math.Max(pixels[i], Math.Max(pixels[i + 1], pixels[i + 2])) <= pixels[i + 3]);
    }
}
