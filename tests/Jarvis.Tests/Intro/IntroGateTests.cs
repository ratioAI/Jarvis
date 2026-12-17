using Jarvis.Core.Input;
using Jarvis.Core.Intro;

namespace Jarvis.Tests.Intro;

public class IntroGateTests
{
    [Theory]
    [InlineData(UiAction.Confirm)]
    [InlineData(UiAction.Back)]
    [InlineData(UiAction.Home)]
    public void Gate_SwallowsActionsWhileActive(UiAction action)
    {
        var gate = new IntroGate();
        int skips = 0;
        gate.SkipRequested += () => skips++;
        gate.Begin();

        Assert.True(gate.TryConsume(action));
        Assert.Equal(1, skips);
        Assert.True(gate.IsActive);
    }

    [Theory]
    [InlineData(UiAction.Down)]
    [InlineData(UiAction.Options)]
    [InlineData(UiAction.Menu)]
    public void Gate_SwallowsOtherActionsWithoutSkipping(UiAction action)
    {
        var gate = new IntroGate();
        int skips = 0;
        gate.SkipRequested += () => skips++;
        gate.Begin();

        Assert.True(gate.TryConsume(action));
        Assert.Equal(0, skips);
    }

    [Fact]
    public void Gate_SkipsOnlyOnce()
    {
        var gate = new IntroGate();
        int skips = 0;
        gate.SkipRequested += () => skips++;
        gate.Begin();

        gate.TryConsume(UiAction.Confirm);
        gate.TryConsume(UiAction.Back);

        Assert.Equal(1, skips);
    }

    [Fact]
    public void Gate_PassesActionsAfterFinish()
    {
        var gate = new IntroGate();
        int skips = 0;
        gate.SkipRequested += () => skips++;
        gate.Begin();
        gate.Finish();

        Assert.False(gate.IsActive);
        Assert.False(gate.TryConsume(UiAction.Confirm));
        Assert.False(gate.TryConsume(UiAction.Home));
        Assert.Equal(0, skips);
    }

    [Fact]
    public void Gate_PassesActionsWithoutIntro()
    {
        var gate = new IntroGate();

        Assert.False(gate.IsActive);
        Assert.False(gate.TryConsume(UiAction.Confirm));
    }
}
