using Jarvis.Core.Intro;

namespace Jarvis.Tests.Intro;

public class IntroStartRuleTests
{
    [Fact]
    public void ShouldBegin_WaitsInTheDarkUntilEverythingIsLoaded()
    {
        Assert.False(IntroStartRule.ShouldBegin(Seconds(20), Seconds(18), isLoaded: false));
        Assert.True(IntroStartRule.ShouldBegin(Seconds(20), Seconds(18), isLoaded: true));
    }

    [Fact]
    public void ShouldBegin_ShowsTheDarkRoomFirst_EvenIfLoadingWasQuick()
    {
        Assert.False(IntroStartRule.ShouldBegin(Seconds(1), Seconds(0), isLoaded: true));
        Assert.False(IntroStartRule.ShouldBegin(Seconds(2.5), Seconds(1.7), isLoaded: true));
        Assert.True(IntroStartRule.ShouldBegin(Seconds(2.6), Seconds(1.8), isLoaded: true));
    }

    /// <summary>Ein Laufwerk, das nie antwortet, darf die Konsole nicht im Dunkeln festhalten.</summary>
    [Fact]
    public void ShouldBegin_GivesUpAfterAMinute()
    {
        Assert.False(IntroStartRule.ShouldBegin(Seconds(59), Seconds(57), isLoaded: false));
        Assert.True(IntroStartRule.ShouldBegin(Seconds(60), Seconds(58), isLoaded: false));
    }

    private static TimeSpan Seconds(double value) => TimeSpan.FromSeconds(value);
}
