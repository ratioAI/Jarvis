namespace Jarvis.Core.Settings;

/// <summary>Alle Dateien der Konsole liegen unter einem Ordner; Tests und Vorschau geben einen eigenen an.</summary>
public sealed class AppPaths
{
    public AppPaths(string root) => Root = root;

    public static AppPaths ForCurrentUser() =>
        new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Jarvis"));

    public string Root { get; }
    public string SettingsFile => Path.Combine(Root, "settings.json");
    public string LibraryFile => Path.Combine(Root, "library.json");
    /// <summary>API-Schlüssel und Ähnliches; liegt nie im Repo.</summary>
    public string SecretsFile => Path.Combine(Root, "secrets.json");
    public string CoversDirectory => Path.Combine(Root, "covers");
    public string LogsDirectory => Path.Combine(Root, "logs");
    public string WebViewDirectory => Path.Combine(Root, "webview");
    public string EdgeProfileDirectory => Path.Combine(Root, "edge-profile");
    public string UpdatesDirectory => Path.Combine(Root, "updates");
    /// <summary>Bildfolgen des Haustiers. Der Ordner wird von Hand befüllt: Die Konsole legt ihn nie an und schreibt nie hinein.</summary>
    public string PetDirectory => Path.Combine(Root, "pet");

    public void EnsureCreated()
    {
        foreach (var dir in new[] { Root, CoversDirectory, LogsDirectory, WebViewDirectory, EdgeProfileDirectory, UpdatesDirectory })
            Directory.CreateDirectory(dir);
    }
}
