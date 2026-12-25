using System.Collections.Frozen;

namespace Jarvis.Core.Browser;

/// <summary>
/// Werbe- und Popup-Netze aus AdDomains.txt. Werbung, die eine Seite von ihrer eigenen Adresse lädt (etwa YouTube),
/// lässt sich so nicht erkennen.
/// </summary>
public static class AdBlockList
{
    private const string ResourceName = "Jarvis.Core.Browser.AdDomains.txt";
    private const char CommentSign = '#';

    public static IReadOnlyList<string> Domains { get; } = ReadDomains();

    /// <summary>
    /// Muster mit „*“ für WebView2, damit nur Verdächtiges beim Browser nachfragt. Sie treffen auch Adressen, die eine
    /// Werbeadresse nur als Parameter tragen; ob gesperrt wird, entscheidet deshalb <see cref="Contains"/>.
    /// </summary>
    public static IReadOnlyList<string> UrlPatterns { get; } =
        Domains.SelectMany(domain => new[] { $"*://{domain}/*", $"*://*.{domain}/*" }).ToList();

    private static readonly FrozenSet<string> Lookup = Domains.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gehört die Adresse zu einem Werbenetz, auch über eine Subdomain?</summary>
    public static bool Contains(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return false;
        string host = uri.Host;
        while (host.Length > 0)
        {
            if (Lookup.Contains(host)) return true;
            int dot = host.IndexOf('.');
            if (dot < 0) return false;
            host = host[(dot + 1)..];
        }
        return false;
    }

    private static List<string> ReadDomains()
    {
        using var stream = typeof(AdBlockList).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"{ResourceName} fehlt im Programm.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd()
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(line => line[0] != CommentSign)
            .ToList();
    }
}
