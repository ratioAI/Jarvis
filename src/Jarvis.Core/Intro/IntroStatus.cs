using Jarvis.Core.Vpn;

namespace Jarvis.Core.Intro;

/// <summary>Eine Systemmeldung des Intros; was nicht in Ordnung ist, hebt das Intro farblich ab.</summary>
public sealed record IntroStatusLine(string Label, string Value, bool IsOk);

/// <summary>
/// Die Systemzeilen, die das Intro beim Hochfahren meldet. Es sind echte Werte, weil erfundene Meldungen das Intro
/// zur Kulisse machen würden; was noch lädt oder fehlt, steht deshalb auch so da.
/// </summary>
public static class IntroStatus
{
    public static IReadOnlyList<IntroStatusLine> Lines(int pads, int? games, VpnSnapshot vpn, bool network, string version) =>
    [
        new("Controller", pads > 0 ? $"{pads} verbunden" : "keiner verbunden", pads > 0),
        DescribeLibrary(games),
        new("VPN", DescribeVpn(vpn), vpn.IsConnected),
        new("Netzwerk", network ? "verbunden" : "getrennt", network),
        new("Version", version, true),
    ];

    /// <summary>Ohne Zahl lädt die Bibliothek noch. Eine leere Bibliothek gilt als Hinweis, weil dann der Startbildschirm leer bleibt.</summary>
    private static IntroStatusLine DescribeLibrary(int? games) => games switch
    {
        null => new("Bibliothek", "wird geladen", false),
        0 => new("Bibliothek", "keine Spiele", false),
        1 => new("Bibliothek", "1 Spiel", true),
        _ => new("Bibliothek", $"{games} Spiele", true),
    };

    private static string DescribeVpn(VpnSnapshot vpn) => vpn.State switch
    {
        VpnState.Connected => $"verbunden · {vpn.Country.ToUpperInvariant()}",
        VpnState.Connecting or VpnState.Unknown => "verbindet …",
        VpnState.Down => "getrennt",
        VpnState.Unavailable => "nicht erreichbar",
        _ => "gesperrt",
    };
}
