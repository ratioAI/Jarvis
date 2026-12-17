namespace Jarvis.Core.Diagnostics;

/// <summary>Zähler der Prozessorzeit wie von GetSystemTimes; Kernel enthält die Leerlaufzeit, wie Windows sie meldet.</summary>
public readonly record struct CpuTimes(ulong Idle, ulong Kernel, ulong User);

/// <summary>
/// Auslastung für die Systemanzeige der oberen Leiste. Windows liefert nur fortlaufende Zähler; die Auslastung ergibt
/// sich erst aus zwei Messungen, deshalb rechnet sie hier testbar ohne Windows.
/// </summary>
public static class SystemLoad
{
    private const double FullPercent = 100;

    /// <summary>Anteil der Zeit zwischen zwei Messungen, in der die Prozessoren nicht im Leerlauf waren.</summary>
    public static double ComputeCpuPercent(CpuTimes earlier, CpuTimes later)
    {
        ulong elapsed = later.Kernel - earlier.Kernel + later.User - earlier.User;
        if (elapsed == 0) return 0;
        ulong idle = later.Idle - earlier.Idle;
        return FullPercent * (elapsed - idle) / elapsed;
    }

    public static double ComputeMemoryPercent(ulong total, ulong available) => FullPercent * (total - available) / total;

    /// <summary>Ganze Prozent reichen: Nachkommastellen würden in der Leiste nur flackern.</summary>
    public static string Describe(double cpuPercent, double memoryPercent) =>
        $"CPU {RoundToWholePercent(cpuPercent)} % · RAM {RoundToWholePercent(memoryPercent)} %";

    private static int RoundToWholePercent(double percent) => (int)Math.Round(percent, MidpointRounding.AwayFromZero);
}
