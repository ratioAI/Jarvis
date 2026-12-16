using Jarvis.Core.Library;
using Jarvis.Core.Library.Scanners;
using Jarvis.Core.Settings;

namespace Jarvis.Tests.Library;

public class LibraryCheckTests
{
    private const string SteamDir = @"C:\Program Files (x86)\Steam";

    private readonly ProbeRecorder _recorder = new();

    /// <summary>Ein Scanner, der vorgegebene Abfragen macht und dann Spiele, Probleme oder einen Fehler liefert.</summary>
    private sealed class ScriptedScanner(GameSource source, Action<ICollection<ScanProblem>> scan) : ILibraryScanner
    {
        public GameSource Source => source;

        public IEnumerable<GameEntry> Scan(ICollection<ScanProblem> problems)
        {
            scan(problems);
            return [];
        }
    }

    private static GameEntry Game(string title, GameSource source = GameSource.Steam) => new()
    {
        Id = $"{source}:{title}",
        Title = title,
        Source = source,
        Launch = LaunchTarget.ForUri($"test://{title}"),
    };

    [Fact]
    public void FileReader_RecordsWhatWasLookedFor()
    {
        var files = new RecordingFileSystemReader(new FakeFileSystem().AddFile(@"C:\Spiele\a.txt", "Inhalt"), _recorder);

        Assert.True(files.FileExists(@"C:\Spiele\a.txt"));
        Assert.False(files.DirectoryExists(@"D:\Fehlt"));
        Assert.Equal("Inhalt", files.ReadAllText(@"C:\Spiele\a.txt"));
        Assert.Single(files.EnumerateFiles(@"C:\Spiele", "*.txt"));

        Assert.Equal(
        [
            new Probe(ProbeOutcome.Found, @"Datei C:\Spiele\a.txt"),
            new Probe(ProbeOutcome.Missing, @"Ordner D:\Fehlt"),
            new Probe(ProbeOutcome.Found, @"*.txt in C:\Spiele: 1"),
        ], _recorder.Probes);
    }

    [Fact]
    public void FileReader_RecordsReadFailureAndPassesItOn()
    {
        var files = new RecordingFileSystemReader(new FakeFileSystem(), _recorder);

        Assert.Throws<FileNotFoundException>(() => files.ReadAllText(@"C:\fehlt.json"));

        var probe = Assert.Single(_recorder.Probes);
        Assert.Equal(ProbeOutcome.Failed, probe.Outcome);
        Assert.StartsWith(@"Datei lesen C:\fehlt.json", probe.Text);
    }

    [Fact]
    public void RegistryReader_RecordsKeyValueAndShortensLongValues()
    {
        var longValue = new string('x', 300);
        var registry = new RecordingRegistryReader(new FakeRegistry()
            .AddKey(RegistryRoot.CurrentUser, @"Software\Valve\Steam", ("SteamPath", "c:/steam"))
            .AddKey(RegistryRoot.LocalMachine, @"SOFTWARE\Lang", ("Befehl", longValue)), _recorder);

        Assert.Equal("c:/steam", registry.GetString(RegistryRoot.CurrentUser, @"Software\Valve\Steam", "SteamPath"));
        Assert.Null(registry.GetString(RegistryRoot.LocalMachine, @"SOFTWARE\GOG.com", "path"));
        Assert.Equal(longValue, registry.GetString(RegistryRoot.LocalMachine, @"SOFTWARE\Lang", "Befehl"));

        Assert.Equal(new Probe(ProbeOutcome.Found, @"HKCU\Software\Valve\Steam → SteamPath = c:/steam"), _recorder.Probes[0]);
        Assert.Equal(new Probe(ProbeOutcome.Missing, @"HKLM\SOFTWARE\GOG.com → path"), _recorder.Probes[1]);
        Assert.EndsWith("…", _recorder.Probes[2].Text);
        Assert.True(_recorder.Probes[2].Text.Length < longValue.Length);
    }

    [Fact]
    public void Recorder_ListsRepeatedProbesOnce()
    {
        var files = new RecordingFileSystemReader(new FakeFileSystem(), _recorder);

        files.DirectoryExists(@"C:\Epic");
        files.DirectoryExists(@"C:\Epic");

        Assert.Single(_recorder.Probes);
    }

    [Fact]
    public void Run_ReportsRealScannerWithItsLookups()
    {
        // Steam zählt ein Spiel nur mit vorhandenem Spielordner.
        var files = new FakeFileSystem()
            .AddSample($@"{SteamDir}\steamapps\appmanifest_570.acf", "Steam/appmanifest_570.acf")
            .AddDirectory($@"{SteamDir}\steamapps\common\dota 2 beta");
        var registry = new FakeRegistry().AddKey(RegistryRoot.CurrentUser, @"Software\Valve\Steam", ("SteamPath", "c:/program files (x86)/steam"));
        var scanner = new SteamScanner(new RecordingFileSystemReader(files, _recorder), new RecordingRegistryReader(registry, _recorder));

        var check = Assert.Single(LibraryCheck.Run([scanner], _recorder, new LibrarySettings()));

        Assert.Equal(GameSource.Steam, check.Source);
        Assert.True(check.IsEnabled);
        Assert.Equal("steam:570", Assert.Single(check.Games).Id);
        Assert.Contains(check.Probes, probe => probe.Outcome == ProbeOutcome.Found && probe.Text.Contains("SteamPath"));
        Assert.Contains(check.Probes, probe => probe.Outcome == ProbeOutcome.Missing && probe.Text.EndsWith("libraryfolders.vdf"));
    }

    [Fact]
    public void Run_KeepsSourcesApartAndChecksDisabledOnes()
    {
        var scanners = new ILibraryScanner[]
        {
            new ScriptedScanner(GameSource.Steam, _ => _recorder.Record(ProbeOutcome.Found, "Steam-Abfrage")),
            new ScriptedScanner(GameSource.Epic, problems =>
            {
                _recorder.Record(ProbeOutcome.Missing, "Epic-Abfrage");
                problems.Add(new ScanProblem(GameSource.Epic, "kaputtes Manifest"));
            }),
        };
        var settings = new LibrarySettings { DisabledSources = [GameSource.Epic] };

        var checks = LibraryCheck.Run(scanners, _recorder, settings);

        Assert.Equal("Steam-Abfrage", Assert.Single(checks[0].Probes).Text);
        Assert.Equal("Epic-Abfrage", Assert.Single(checks[1].Probes).Text);
        Assert.False(checks[1].IsEnabled);
        Assert.Equal("kaputtes Manifest", Assert.Single(checks[1].Problems));
    }

    [Fact]
    public void Run_OneBrokenSourceDoesNotStopTheOthers()
    {
        var scanners = new ILibraryScanner[]
        {
            new ScriptedScanner(GameSource.Gog, _ => throw new InvalidOperationException("Programmierfehler")),
            new ScriptedScanner(GameSource.Riot, _ => _recorder.Record(ProbeOutcome.Found, "Riot-Abfrage")),
        };

        var checks = LibraryCheck.Run(scanners, _recorder, new LibrarySettings());

        Assert.Contains("Programmierfehler", checks[0].Failure);
        Assert.Null(checks[1].Failure);
        Assert.Single(checks[1].Probes);
    }

    [Fact]
    public void Format_ShowsHeadingsMarkersAndGames()
    {
        var checks = new[]
        {
            new SourceCheck(GameSource.Steam, true, [new Probe(ProbeOutcome.Found, "Ordner C:\\Steam")], [Game("Dota 2")], [], null),
            new SourceCheck(GameSource.Epic, false, [new Probe(ProbeOutcome.Missing, "Ordner C:\\Epic")], [], ["kaputt"], null),
            new SourceCheck(GameSource.Extra, true, [], [], [], "IOException: gesperrt"),
        };

        var lines = LibraryCheck.Format(checks, ["Jarvis 0.1.0 · Konto Konsole"]).Split(Environment.NewLine);

        Assert.Contains("Jarvis 0.1.0 · Konto Konsole", lines);
        Assert.Contains(lines, line => line.StartsWith("Gefunden: 1 Spiel,"));
        Assert.Contains("Steam: 1 Spiel", lines);
        Assert.Contains("  ✓ Ordner C:\\Steam", lines);
        Assert.Contains("  • Dota 2 · test://Dota 2", lines);
        Assert.Contains("Epic (in den Einstellungen aus): 0 Spiele", lines);
        Assert.Contains("  ✗ Ordner C:\\Epic", lines);
        Assert.Contains("  ! kaputt", lines);
        Assert.Contains("Weitere Programme: 0 Spiele", lines);
        Assert.Contains("  ! Quelle abgebrochen: IOException: gesperrt", lines);
    }

    [Fact]
    public void Format_CutsOnlyMissingProbesAndKeepsWhatWasFound()
    {
        var probes = Enumerable.Range(0, LibraryCheck.MaxMissingProbesPerSource + 5)
            .Select(i => new Probe(ProbeOutcome.Missing, $"Paket {i}"))
            .Append(new Probe(ProbeOutcome.Found, "Datei D:\\XboxGames\\Spiel\\MicrosoftGame.config"))
            .Append(new Probe(ProbeOutcome.Failed, "Store-Paket übersprungen"))
            .ToList();

        var lines = LibraryCheck.Format([new SourceCheck(GameSource.Xbox, true, probes, [], [], null)], []).Split(Environment.NewLine);

        Assert.Contains($"  ✗ Paket {LibraryCheck.MaxMissingProbesPerSource - 1}", lines);
        Assert.DoesNotContain($"  ✗ Paket {LibraryCheck.MaxMissingProbesPerSource}", lines);
        Assert.Contains("  ✓ Datei D:\\XboxGames\\Spiel\\MicrosoftGame.config", lines);
        Assert.Contains("  ! Store-Paket übersprungen", lines);
        Assert.Contains("  … und 5 weitere fehlende Abfragen", lines);
    }

    [Fact]
    public void RegistryReader_CountsInstalledAppsWithoutListingTheirValues()
    {
        const string uninstall = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
        var registry = new RecordingRegistryReader(new FakeRegistry()
            .AddKey(RegistryRoot.LocalMachine, $@"{uninstall}\Fremde App", ("Publisher", "Jemand"))
            .AddKey(RegistryRoot.LocalMachine, $@"{uninstall}\Battle.net", ("Publisher", "Blizzard Entertainment")), _recorder);

        foreach (var key in registry.GetSubKeyNames(RegistryRoot.LocalMachine, uninstall))
            registry.GetString(RegistryRoot.LocalMachine, $@"{uninstall}\{key}", "Publisher");

        var probe = Assert.Single(_recorder.Probes);
        Assert.Equal($@"Unterschlüssel von HKLM\{uninstall}: 2", probe.Text);
    }
}
