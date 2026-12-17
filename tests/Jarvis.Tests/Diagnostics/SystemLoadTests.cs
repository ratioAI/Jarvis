using Jarvis.Core.Diagnostics;

namespace Jarvis.Tests.Diagnostics;

public class SystemLoadTests
{
    private const ulong GiB = 1024UL * 1024 * 1024;

    [Fact]
    public void Cpu_IsBusyShareOfElapsed()
    {
        var earlier = new CpuTimes(Idle: 1000, Kernel: 3000, User: 2000);
        var later = new CpuTimes(Idle: 1050, Kernel: 3080, User: 2020);

        Assert.Equal(50, SystemLoad.ComputeCpuPercent(earlier, later), precision: 6);
    }

    [Fact]
    public void Cpu_NoElapsedIsZero()
    {
        var times = new CpuTimes(Idle: 1000, Kernel: 3000, User: 2000);

        Assert.Equal(0, SystemLoad.ComputeCpuPercent(times, times));
    }

    [Fact]
    public void Cpu_SinceBootWhenNothingWasReadBefore()
    {
        var later = new CpuTimes(Idle: 750, Kernel: 900, User: 100);

        Assert.Equal(25, SystemLoad.ComputeCpuPercent(default, later), precision: 6);
    }

    [Fact]
    public void Memory_IsUsedShare() =>
        Assert.Equal(62.5, SystemLoad.ComputeMemoryPercent(total: 16 * GiB, available: 6 * GiB), precision: 6);

    [Theory]
    [InlineData(12.4, 41.6, "CPU 12 % · RAM 42 %")]
    [InlineData(0, 100, "CPU 0 % · RAM 100 %")]
    [InlineData(62.5, 7.5, "CPU 63 % · RAM 8 %")]
    public void Describe_RoundsToWholePercent(double cpu, double memory, string expected) =>
        Assert.Equal(expected, SystemLoad.Describe(cpu, memory));
}
