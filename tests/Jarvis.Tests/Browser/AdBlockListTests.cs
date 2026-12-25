using Jarvis.Core.Browser;
using Jarvis.Core.Settings;
using Jarvis.Core.Streaming;

namespace Jarvis.Tests.Browser;

public class AdBlockListTests
{
    [Theory]
    [InlineData("https://doubleclick.net/ad.js")]
    [InlineData("https://googleads.g.doubleclick.net/pagead/ads?x=1")]
    [InlineData("http://ADS.Doubleclick.NET:8080/")]
    [InlineData("wss://live.popads.net/socket")]
    public void Contains_AdHostAndItsSubdomains(string url) => Assert.True(AdBlockList.Contains(url));

    [Theory]
    [InlineData("https://notdoubleclick.net/")]
    [InlineData("https://doubleclick.net.example.com/")]
    [InlineData("https://example.com/weiter?ziel=https://ad.doubleclick.net/klick")]
    [InlineData("https://example.com/doubleclick.net/bild.png")]
    [InlineData("about:blank")]
    [InlineData("data:text/html,doubleclick.net")]
    [InlineData("kein link")]
    [InlineData("")]
    public void Contains_LeavesOtherAddressesAlone(string url) => Assert.False(AdBlockList.Contains(url));

    /// <summary>Ein Tippfehler in der Liste sperrte sonst still die falsche Seite oder gar nichts.</summary>
    [Fact]
    public void Domains_AreCleanHostNames()
    {
        Assert.NotEmpty(AdBlockList.Domains);
        Assert.All(AdBlockList.Domains, domain => Assert.Matches(@"^[a-z0-9-]+(\.[a-z0-9-]+)+$", domain));
        Assert.Equal(AdBlockList.Domains.Count, AdBlockList.Domains.Distinct().Count());
    }

    [Fact]
    public void Domains_NeverCoverPagesTheConsoleOpensItself()
    {
        var own = StreamingCatalog.Defaults.Select(tile => tile.Url)
            .Concat(BrowserSettings.DefaultQuickTiles().Select(tile => tile.Url))
            .Concat(SearchEngines.All.Select(engine => engine.QueryPrefix));

        Assert.All(own, url => Assert.False(AdBlockList.Contains(url), url));
    }

    [Fact]
    public void UrlPatterns_CoverTheDomainAndItsSubdomains()
    {
        Assert.Contains("*://doubleclick.net/*", AdBlockList.UrlPatterns);
        Assert.Contains("*://*.doubleclick.net/*", AdBlockList.UrlPatterns);
        Assert.Equal(AdBlockList.Domains.Count * 2, AdBlockList.UrlPatterns.Count);
    }

    /// <summary>Auch wer Jarvis schon benutzt, soll nach dem Update keine Werbung sehen.</summary>
    [Fact]
    public void Setting_IsOnUnlessSwitchedOff()
    {
        Assert.True(new BrowserSettings().BlockAds);
        Assert.True(System.Text.Json.JsonSerializer.Deserialize<BrowserSettings>("{}")!.BlockAds);
    }
}
