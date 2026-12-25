using Jarvis.Core.Watchdog;

namespace Jarvis.Tests.Watchdog;

public sealed class WatchdogInstanceTests
{
    [Fact]
    public void IsRunning_FollowsTheMutexOfTheWatchdog()
    {
        using (new Mutex(true, WatchdogInstance.MutexName)) Assert.True(WatchdogInstance.IsRunning());

        Assert.False(WatchdogInstance.IsRunning());
    }
}
