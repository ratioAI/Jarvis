namespace Jarvis.Core.Library;

public enum ProbeOutcome
{
    Found,
    Missing,
    Failed,
}

/// <summary>Eine Abfrage eines Scanners, z. B. „Ordner C:\Program Files\Epic Games“ mit dem Ergebnis.</summary>
public sealed record Probe(ProbeOutcome Outcome, string Text);

/// <summary>Sammelt die Abfragen der Scanner für die Bibliotheksprüfung; je Quelle mit <see cref="Clear"/> neu beginnen.</summary>
public sealed class ProbeRecorder
{
    private readonly List<Probe> _probes = [];
    private readonly HashSet<Probe> _seen = [];

    public IReadOnlyList<Probe> Probes => _probes;

    public void Clear()
    {
        _probes.Clear();
        _seen.Clear();
    }

    /// <summary>Wiederholte gleiche Abfragen erscheinen nur einmal, sonst wäre der Bericht voller Dubletten.</summary>
    public void Record(ProbeOutcome outcome, string text)
    {
        var probe = new Probe(outcome, text);
        if (_seen.Add(probe)) _probes.Add(probe);
    }

    public void RecordCount(string text, int count) =>
        Record(count > 0 ? ProbeOutcome.Found : ProbeOutcome.Missing, $"{text}: {count}");

    /// <summary>Führt eine Abfrage aus und hält einen Lesefehler fest, bevor er an den Scanner weitergeht.</summary>
    public T Run<T>(string text, Func<T> query)
    {
        try
        {
            return query();
        }
        catch (Exception ex) when (ScanProblem.IsReadFailure(ex))
        {
            Record(ProbeOutcome.Failed, $"{text}: {ex.Message}");
            throw;
        }
    }
}

/// <summary>Reicht alle Zugriffe an das echte Dateisystem durch und schreibt mit, was gesucht wurde.</summary>
public sealed class RecordingFileSystemReader(IFileSystemReader inner, ProbeRecorder recorder) : IFileSystemReader
{
    public bool FileExists(string path)
    {
        bool exists = inner.FileExists(path);
        recorder.Record(exists ? ProbeOutcome.Found : ProbeOutcome.Missing, $"Datei {path}");
        return exists;
    }

    public bool DirectoryExists(string path)
    {
        bool exists = inner.DirectoryExists(path);
        recorder.Record(exists ? ProbeOutcome.Found : ProbeOutcome.Missing, $"Ordner {path}");
        return exists;
    }

    public string ReadAllText(string path) => recorder.Run($"Datei lesen {path}", () => inner.ReadAllText(path));

    /// <summary>Die Liste wird hier ganz gelesen, damit die Anzahl im Bericht steht.</summary>
    public IEnumerable<string> EnumerateFiles(string directory, string searchPattern)
    {
        var text = $"{searchPattern} in {directory}";
        var files = recorder.Run(text, () => inner.EnumerateFiles(directory, searchPattern).ToList());
        recorder.RecordCount(text, files.Count);
        return files;
    }

    public IEnumerable<string> EnumerateDirectories(string directory)
    {
        var text = $"Unterordner von {directory}";
        var directories = recorder.Run(text, () => inner.EnumerateDirectories(directory).ToList());
        recorder.RecordCount(text, directories.Count);
        return directories;
    }
}

/// <summary>Reicht Registry-Abfragen durch und schreibt Schlüssel, Wert und Ergebnis mit.</summary>
public sealed class RecordingRegistryReader(IRegistryReader inner, ProbeRecorder recorder) : IRegistryReader
{
    /// <summary>Lange Werte wie Deinstallationsbefehle kürzen, der Anfang reicht zum Prüfen.</summary>
    private const int MaxValueLength = 120;

    /// <summary>
    /// Unter „Installierte Apps“ lesen EA app und Battle.net vier Werte jeder App, auch fremder; davon steht nur die
    /// Anzahl im Bericht. Ein passender Eintrag zeigt sich an den folgenden Ordnerabfragen, einer ohne Namen oder Ordner
    /// bleibt unsichtbar, ebenso die Titelsuche von Ubisoft.
    /// </summary>
    private static readonly string[] QuietKeyPrefixes =
    [
        @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\",
        @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\",
    ];

    public string? GetString(RegistryRoot root, string keyPath, string valueName)
    {
        var value = inner.GetString(root, keyPath, valueName);
        if (QuietKeyPrefixes.Any(prefix => keyPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))) return value;
        var text = $"{Name(root)}\\{keyPath} → {valueName}";
        if (value is null) recorder.Record(ProbeOutcome.Missing, text);
        else recorder.Record(ProbeOutcome.Found, $"{text} = {Shorten(value)}");
        return value;
    }

    public IReadOnlyList<string> GetSubKeyNames(RegistryRoot root, string keyPath)
    {
        var names = inner.GetSubKeyNames(root, keyPath);
        recorder.RecordCount($"Unterschlüssel von {Name(root)}\\{keyPath}", names.Count);
        return names;
    }

    private static string Name(RegistryRoot root) => root == RegistryRoot.LocalMachine ? "HKLM" : "HKCU";

    private static string Shorten(string value) => value.Length <= MaxValueLength ? value : value[..MaxValueLength] + "…";
}

/// <summary>Zählt die installierten Store-Pakete, die der Xbox- und der Minecraft-Scanner durchsuchen.</summary>
public sealed class RecordingPackageSource(IPackageSource inner, ProbeRecorder recorder) : IPackageSource
{
    public IReadOnlyList<InstalledPackage> GetPackages()
    {
        var packages = inner.GetPackages();
        recorder.RecordCount("Installierte Store-Pakete", packages.Count);
        return packages;
    }
}
