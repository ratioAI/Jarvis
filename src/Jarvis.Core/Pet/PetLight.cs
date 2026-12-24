namespace Jarvis.Core.Pet;

/// <summary>Farbe und Stärke eines Lichts, linear: Das Doppelte ist doppelt so viel Licht.</summary>
public readonly record struct LightColor(double Red, double Green, double Blue)
{
    /// <summary>Doppelt so viel Licht ist auf dem Bildschirm nicht doppelt so hell.</summary>
    internal const double ScreenGamma = 2.2;

    public static readonly LightColor White = new(1, 1, 1);

    public static LightColor operator +(LightColor a, LightColor b) => new(a.Red + b.Red, a.Green + b.Green, a.Blue + b.Blue);

    public static LightColor operator *(LightColor color, double share) => new(color.Red * share, color.Green * share, color.Blue * share);

    public static LightColor operator *(LightColor a, LightColor b) => new(a.Red * b.Red, a.Green * b.Green, a.Blue * b.Blue);
}

/// <summary>
/// Licht, das gerade aus jeder Richtung auf das Haustier fällt, verglichen mit dem ruhigen Licht, in dem seine Bilder
/// aufgenommen sind: von vorn, von Fenster und Bank hinter ihm, von Baum und Girlande links und vom Kratzbaum nebenan.
/// </summary>
public readonly record struct PetLight(LightColor Front, LightColor Behind, LightColor Left, LightColor Near)
{
    /// <summary>So, wie die Bilder aufgenommen sind.</summary>
    public static readonly PetLight Calm = new(LightColor.White, LightColor.White, LightColor.White, LightColor.White);

    public static PetLight Mix(PetLight from, PetLight to, double share) => new(
        from.Front * (1 - share) + to.Front * share,
        from.Behind * (1 - share) + to.Behind * share,
        from.Left * (1 - share) + to.Left * share,
        from.Near * (1 - share) + to.Near * share);

    /// <summary>Als fiele all dieses Licht durch ein farbiges Glas.</summary>
    public PetLight Tinted(LightColor glass) => new(Front * glass, Behind * glass, Left * glass, Near * glass);
}
