using Jarvis.Core.Intro;

namespace Jarvis.Tests.Intro;

public class GreetingTests
{
    [Theory]
    [InlineData(7, "Guten Morgen")]
    [InlineData(13, "Guten Tag")]
    [InlineData(21, "Guten Abend")]
    [InlineData(2, "Guten Abend")]
    public void Greeting_FollowsTimeOfDay(int hour, string expected) =>
        Assert.Equal(expected, Greeting.Compose(At(hour), name: null));

    [Fact]
    public void Greeting_AddsTheName()
    {
        Assert.Equal("Guten Abend, Alexander", Greeting.Compose(At(21), "Alexander"));
        Assert.Equal("Guten Abend, Alexander", Greeting.Compose(At(21), "  Alexander "));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Greeting_BlankNameCountsAsNone(string name) =>
        Assert.Equal("Guten Abend", Greeting.Compose(At(21), name));

    private static DateTime At(int hour) => new(2026, 12, 17, hour, 0, 0);
}
