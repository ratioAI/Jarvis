using System.Runtime.InteropServices;
using Jarvis.Core.Diagnostics;

namespace Jarvis.App.Windows;

/// <summary>
/// Liest Prozessor- und Speicherauslastung für die obere Leiste. Die Prozessorlast gilt jeweils seit dem letzten Lesen;
/// beim ersten Mal ist das der Schnitt seit dem Hochfahren, damit die Leiste sofort einen Wert zeigt.
/// </summary>
public sealed class SystemLoadReader
{
    private CpuTimes _earlier;

    /// <returns>false, wenn Windows einen der Zähler nicht geliefert hat; die Leiste behält dann den alten Wert.</returns>
    public bool TryRead(out double cpuPercent, out double memoryPercent)
    {
        cpuPercent = memoryPercent = 0;
        if (!GetSystemTimes(out ulong idle, out ulong kernel, out ulong user)) return false;
        var memory = new MEMORYSTATUSEX { Length = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (!GlobalMemoryStatusEx(ref memory)) return false;

        var now = new CpuTimes(idle, kernel, user);
        cpuPercent = SystemLoad.ComputeCpuPercent(_earlier, now);
        _earlier = now;
        memoryPercent = SystemLoad.ComputeMemoryPercent(memory.TotalPhys, memory.AvailPhys);
        return true;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    /// <summary>Die Zeiten kommen als FILETIME; ihr Aufbau aus zwei 32-Bit-Hälften entspricht einem ulong.</summary>
    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out ulong idleTime, out ulong kernelTime, out ulong userTime);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX buffer);
}
