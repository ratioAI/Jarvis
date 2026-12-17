using Jarvis.Core.Intro;
using Jarvis.Core.Vpn;

namespace Jarvis.Tests.Intro;

public class IntroStatusTests
{
    private static readonly VpnSnapshot ConnectedGermany = new(VpnState.Connected, "DE");

    [Fact]
    public void IntroStatus_ShowsLoadingLibrary()
    {
        var lines = IntroStatus.Lines(pads: 2, games: null, ConnectedGermany, network: true, version: "0.3.0");

        var library = Assert.Single(lines, line => line.Label == "Bibliothek");
        Assert.Equal("wird geladen", library.Value);
        Assert.False(library.IsOk);
    }

    [Fact]
    public void IntroStatus_ShowsCounts()
    {
        var lines = IntroStatus.Lines(pads: 2, games: 42, ConnectedGermany, network: true, version: "0.3.0");

        Assert.Equal(["Controller", "Bibliothek", "VPN", "Netzwerk", "Version"], lines.Select(line => line.Label));
        Assert.Equal(["2 verbunden", "42 Spiele", "verbunden · DE", "verbunden", "0.3.0"], lines.Select(line => line.Value));
        Assert.All(lines, line => Assert.True(line.IsOk));
    }

    [Fact]
    public void IntroStatus_FlagsWhatIsMissing()
    {
        var lines = IntroStatus.Lines(pads: 0, games: 0, new VpnSnapshot(VpnState.Down, "DE"), network: false, version: "0.3.0");

        Assert.Equal(["keiner verbunden", "keine Spiele", "getrennt", "getrennt", "0.3.0"], lines.Select(line => line.Value));
        Assert.Equal([false, false, false, false, true], lines.Select(line => line.IsOk));
    }

    [Theory]
    [InlineData(1, "1 Spiel")]
    [InlineData(2, "2 Spiele")]
    public void IntroStatus_CountsGamesInGerman(int games, string expected) =>
        Assert.Equal(expected, IntroStatus.Lines(1, games, ConnectedGermany, network: true, "0.3.0")[1].Value);

    [Theory]
    [InlineData(VpnState.Unknown, "verbindet …")]
    [InlineData(VpnState.Connecting, "verbindet …")]
    [InlineData(VpnState.Unavailable, "nicht erreichbar")]
    [InlineData(VpnState.Disabled, "gesperrt")]
    public void IntroStatus_NamesVpnStates(VpnState state, string expected)
    {
        var vpn = IntroStatus.Lines(1, 42, new VpnSnapshot(state, "DE"), network: true, "0.3.0")[2];

        Assert.Equal(expected, vpn.Value);
        Assert.False(vpn.IsOk);
    }
}
