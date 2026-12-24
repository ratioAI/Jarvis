using Jarvis.Core.Intro;

namespace Jarvis.Tests.Intro;

public sealed class HomeMusicRuleTests
{
    private static readonly MusicSituation Quiet = new(IsWanted: true, IsConsoleInFront: true);
    private readonly HomeMusicRule _rule = new();

    [Fact]
    public void Music_PlaysOnWhileNothingElseNeedsTheSound()
    {
        Assert.True(ShouldPlay(0, Quiet, isPlaying: true));
        Assert.True(ShouldPlay(3600, Quiet, isPlaying: true));
    }

    [Theory]
    [InlineData("aus")]
    [InlineData("dahinter")]
    [InlineData("dunkel")]
    [InlineData("Spiel")]
    [InlineData("Streaming")]
    [InlineData("Browser")]
    public void Music_MakesRoomAtOnce(string reason) =>
        Assert.False(ShouldPlay(0, reason switch
        {
            "aus" => Quiet with { IsWanted = false },
            "dahinter" => Quiet with { IsConsoleInFront = false },
            "dunkel" => Quiet with { IsScreenBlank = true },
            "Spiel" => Quiet with { IsGameRunning = true },
            "Streaming" => Quiet with { IsStreaming = true },
            _ => Quiet with { IsBrowserHeard = true },
        }, isPlaying: true));

    [Fact]
    public void Music_ReturnsOnlyAfterAMomentOfQuiet()
    {
        ShouldPlay(0, Quiet with { IsGameRunning = true }, isPlaying: true);
        Assert.False(ShouldPlay(10, Quiet, isPlaying: false));
        Assert.False(ShouldPlay(12, Quiet, isPlaying: false));
        Assert.False(ShouldPlay(12.5, Quiet with { IsConsoleInFront = false }, isPlaying: false));   // nur kurz zurück
        Assert.False(ShouldPlay(13.5, Quiet, isPlaying: false));
        Assert.True(ShouldPlay(16.5, Quiet, isPlaying: false));
    }

    [Fact]
    public void MakeRoom_KeepsQuiet_UntilWhatWasStartedHadTimeToAppear()
    {
        ShouldPlay(100, Quiet, isPlaying: true);
        _rule.MakeRoom(At(105));
        Assert.False(ShouldPlay(106, Quiet, isPlaying: true));
        Assert.False(ShouldPlay(119, Quiet, isPlaying: false));
        Assert.True(ShouldPlay(120.5, Quiet, isPlaying: false));
    }

    [Fact]
    public void Failure_IsTriedAgainLaterAndLater()
    {
        ShouldPlay(100, Quiet, isPlaying: true);
        double now = 200;
        foreach (double pause in new double[] { 30, 60, 120, 240, 480, 600, 600 })
        {
            _rule.ReportFailure(At(now));
            Assert.False(ShouldPlay(now + pause - 1, Quiet, isPlaying: false));
            now += pause;
            Assert.True(ShouldPlay(now, Quiet, isPlaying: false));
        }
    }

    [Fact]
    public void Failure_AfterALongTimeOfMusic_IsTriedAgainSoon()
    {
        _rule.ReportFailure(At(0));
        _rule.ReportFailure(At(30));
        ShouldPlay(90, Quiet, isPlaying: false);
        _rule.ReportFailure(At(4000));
        Assert.True(ShouldPlay(4030, Quiet, isPlaying: false));
    }

    [Fact]
    public void Failure_IsForgottenAfterAPause()
    {
        ShouldPlay(0, Quiet, isPlaying: true);
        _rule.ReportFailure(At(10));
        ShouldPlay(12, Quiet with { IsScreenBlank = true }, isPlaying: false);
        ShouldPlay(13, Quiet, isPlaying: false);
        Assert.True(ShouldPlay(16, Quiet, isPlaying: false));
    }

    private bool ShouldPlay(double second, MusicSituation situation, bool isPlaying) => _rule.ShouldPlay(At(second), situation, isPlaying);

    private static TimeSpan At(double second) => TimeSpan.FromSeconds(second);
}
