namespace Jarvis.Core.Pet;

/// <summary>
/// Blendet zwei Bilder des Haustiers ineinander und setzt es in das Licht des Zimmers. Die Farben sind schon mit der
/// Deckkraft vorgerechnet; ein halbtransparenter Fellrand bleibt dabei so durchsichtig, wie er ist.
/// </summary>
public static class PetBlend
{
    private const int Shift = 10;
    private const int One = 1 << Shift;
    private const int BytesPerPixel = 4;
    private const int Colors = 3;
    private const int FullChannel = byte.MaxValue;

    /// <summary>Schreibt nach <paramref name="target"/>, was bei <paramref name="mix"/> zwischen unten (0) und oben (1) liegt.</summary>
    public static void Mix(ReadOnlySpan<byte> under, ReadOnlySpan<byte> top, double mix, Span<byte> target)
    {
        if (under.Length != top.Length || under.Length != target.Length)
            throw new ArgumentException("Die Bilder sind nicht gleich groß.");

        int weight = (int)Math.Round(Math.Clamp(mix, 0, 1) * One);
        int rest = One - weight;
        for (int i = 0; i < target.Length; i++)
            target[i] = (byte)((under[i] * rest + top[i] * weight + One / 2) >> Shift);
    }

    /// <summary>
    /// Beleuchtet ein Bild neu. Die Lichtkarte (siehe <see cref="PetLightMap"/>) ist gröber als das Bild; dazwischen
    /// verläuft das Licht weich. Kein Bildpunkt wird heller, als seine Deckkraft erlaubt.
    /// </summary>
    public static void Relight(byte[] pixels, int width, int height, byte[] map, int mapWidth, int mapHeight, PetLight light, byte[] target)
    {
        if (pixels.Length != width * height * BytesPerPixel || target.Length != pixels.Length)
            throw new ArgumentException("Bild und Ziel sind nicht gleich groß.");
        if (map.Length != mapWidth * mapHeight * BytesPerPixel) throw new ArgumentException("Die Lichtkarte hat die falsche Größe.");

        var gains = new int[mapWidth * mapHeight * Colors];
        Parallel.For(0, mapHeight, row =>
        {
            for (int cell = row * mapWidth; cell < (row + 1) * mapWidth; cell++)
                ComputeGain(map.AsSpan(cell * BytesPerPixel), light, gains.AsSpan(cell * Colors));
        });
        var columns = Enumerable.Range(0, width).Select(x => FindNeighbors(x, width, mapWidth)).ToArray();
        Parallel.For(0, height, y =>
        {
            var (upper, lower, down) = FindNeighbors(y, height, mapHeight);
            var line = new int[mapWidth * Colors];
            for (int i = 0; i < line.Length; i++)
                line[i] = Lerp(gains[upper * line.Length + i], gains[lower * line.Length + i], down);
            int start = y * width * BytesPerPixel;
            RelightLine(pixels.AsSpan(start, width * BytesPerPixel), line, columns, target.AsSpan(start, width * BytesPerPixel));
        });
    }

    private static void RelightLine(ReadOnlySpan<byte> pixels, int[] gains, (int Low, int High, int Share)[] columns, Span<byte> target)
    {
        for (int x = 0, i = 0; x < columns.Length; x++, i += BytesPerPixel)
        {
            byte alpha = pixels[i + Colors];
            target[i + Colors] = alpha;
            var (left, right, over) = columns[x];
            for (int color = 0; color < Colors; color++)
            {
                int gain = Lerp(gains[left * Colors + color], gains[right * Colors + color], over);
                target[i + color] = (byte)Math.Min(alpha, (pixels[i + color] * gain + One / 2) >> Shift);
            }
        }
    }

    /// <summary>Wie viel heller oder dunkler eine Stelle auf dem Bildschirm wird, für Blau, Grün und Rot.</summary>
    private static void ComputeGain(ReadOnlySpan<byte> cell, PetLight light, Span<int> gain)
    {
        double near = cell[0], left = cell[1], behind = cell[2];
        double whole = Math.Max(FullChannel, near + left + behind);
        var color = (light.Behind * behind + light.Left * left + light.Near * near + light.Front * (whole - behind - left - near)) * (1 / whole);
        gain[0] = ToScreen(color.Blue);
        gain[1] = ToScreen(color.Green);
        gain[2] = ToScreen(color.Red);
    }

    private static int ToScreen(double light) => (int)Math.Round(One * Math.Pow(light, 1 / LightColor.ScreenGamma));

    private static (int Low, int High, int Share) FindNeighbors(int position, int count, int mapCount)
    {
        double at = Math.Clamp((position + 0.5) * mapCount / count - 0.5, 0, mapCount - 1);
        int low = (int)at;
        return (low, Math.Min(low + 1, mapCount - 1), (int)Math.Round((at - low) * One));
    }

    private static int Lerp(int from, int to, int share) => from + (((to - from) * share) >> Shift);
}
