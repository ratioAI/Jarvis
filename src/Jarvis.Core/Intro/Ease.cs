namespace Jarvis.Core.Intro;

/// <summary>Verläufe zwischen 0 und 1, aus denen sich der Start zusammensetzt.</summary>
public static class Ease
{
    /// <summary>Schneller Anfang, weiches Ende: So rastet etwas ein.</summary>
    public static double Out(double progress) => 1 - Math.Pow(1 - Math.Clamp(progress, 0, 1), 3);

    /// <summary>Weicher Anfang und weiches Ende: So fährt eine Kamera.</summary>
    public static double InOut(double progress)
    {
        progress = Math.Clamp(progress, 0, 1);
        return progress * progress * (3 - 2 * progress);
    }

    /// <summary>Blitzt bei <paramref name="at"/> auf und verglimmt über <paramref name="length"/> Sekunden.</summary>
    public static double Pulse(double time, double at, double length)
    {
        if (time < at) return 0;
        double left = Math.Max(0, 1 - (time - at) / length);
        return left * left;
    }

    public static double Mix(double from, double to, double share) => from + (to - from) * share;
}
