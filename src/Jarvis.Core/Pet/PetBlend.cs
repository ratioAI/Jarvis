namespace Jarvis.Core.Pet;

/// <summary>
/// Blendet zwei Bilder des Haustiers ineinander. Gerechnet wird je Kanal auf geraden Linien; mit Farben, die schon
/// mit der Deckkraft vorgerechnet sind, bleibt ein halbtransparenter Fellrand dabei so durchsichtig, wie er ist.
/// </summary>
public static class PetBlend
{
    private const int Shift = 8;
    private const int One = 1 << Shift;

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
}
