namespace Jarvis.Core.Intro;

/// <summary>
/// Macht aus der Aufnahme eines einzelnen Lichts im dunklen Zimmer eine Schicht, die sich über andere legen lässt:
/// Schwarz wird durchsichtig, Helles deckt. So addieren sich mehrere Lichter, ohne dass helle Stellen ausfressen.
/// </summary>
public static class Glow
{
    /// <summary>Bis hierhin gilt ein Bildpunkt als schwarz; sonst hellten neun Schichten zusammen die Schatten auf.</summary>
    private const int BlackLevel = 2;

    /// <summary>Rechnet die Bildpunkte (Blau, Grün, Rot, Alpha) an Ort und Stelle in vormultiplizierte Werte um.</summary>
    public static void FromPhoto(Span<byte> pixels)
    {
        for (int i = 0; i + 3 < pixels.Length; i += 4)
        {
            byte blue = Lift(pixels[i]), green = Lift(pixels[i + 1]), red = Lift(pixels[i + 2]);
            pixels[i] = blue;
            pixels[i + 1] = green;
            pixels[i + 2] = red;
            pixels[i + 3] = Math.Max(blue, Math.Max(green, red));
        }
    }

    private static byte Lift(byte value) => (byte)Math.Round(Math.Max(0, value - BlackLevel) * (double)byte.MaxValue / (byte.MaxValue - BlackLevel));
}
