using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Jarvis.Core.Diagnostics;
using Jarvis.Core.Updates;

namespace Jarvis.Tests.Updates;

public sealed class UpdateInstallerTests : IDisposable
{
    private const string ZipName = "Jarvis-win-x64.zip";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "jarvis-tests-" + Guid.NewGuid().ToString("N"));

    public UpdateInstallerTests()
    {
        WriteFiles(InstallDir, new()
        {
            ["Jarvis.exe"] = "alt",
            ["Jarvis.Watchdog.exe"] = "alt",
            [Path.Combine("de", "PresentationCore.resources.dll")] = "alt",
        });
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private string InstallDir => Path.Combine(_root, "Programs", "Jarvis");
    private string UpdatesDir => Path.Combine(_root, "updates");
    private FileLog Log => new(Path.Combine(_root, "waechter.log"));

    private static ConsoleVersion V(string text) => ConsoleVersion.Parse(text);

    private static void WriteFiles(string directory, Dictionary<string, string> files)
    {
        foreach (var (name, content) in files)
        {
            var path = Path.Combine(directory, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
        }
    }

    /// <summary>Baut ein Paket wie build.bat (Dateien direkt im Zip) und legt es wie die Konsole nach dem Download ab.</summary>
    private StagedUpdate Stage(string version, params string[] names)
    {
        var source = Path.Combine(_root, "paket-" + version);
        WriteFiles(source, names.ToDictionary(name => name, _ => "neu " + version));
        var zip = Path.Combine(_root, $"{version}.zip");
        ZipFile.CreateFromDirectory(source, zip);
        var sha = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(zip)));
        var manifest = Encoding.UTF8.GetBytes($$"""{ "version": "{{version}}", "zip": "{{ZipName}}", "sha256": "{{sha}}" }""");
        return StagedUpdate.Stage(UpdatesDir, manifest, zip);
    }

    private StagedUpdate StageComplete(string version) =>
        Stage(version, "Jarvis.exe", "Jarvis.Watchdog.exe", "Jarvis.Core.dll");

    private string Installed(string name) => File.ReadAllText(Path.Combine(InstallDir, name));

    [Fact]
    public void Staged_FindsNewestPendingVersion()
    {
        StageComplete("0.2.0");
        StageComplete("0.3.0");
        Directory.CreateDirectory(Path.Combine(UpdatesDir, "0.4.0.download"));
        Directory.CreateDirectory(Path.Combine(UpdatesDir, "0.5.0"));

        Assert.Equal(V("0.3.0"), StagedUpdate.TryGetPending(UpdatesDir, V("0.1.0"))?.Manifest.Version);
        Assert.Null(StagedUpdate.TryGetPending(UpdatesDir, V("0.3.0")));
        Assert.Null(StagedUpdate.TryGetPending(Path.Combine(_root, "fehlt"), V("0.1.0")));
    }

    [Fact]
    public void Install_SwapsFilesAndKeepsOldVersion()
    {
        var staged = StageComplete("0.2.0");

        var result = UpdateInstaller.Apply(staged, InstallDir);

        Assert.Equal(InstallOutcome.Installed, result.Outcome);
        Assert.Equal("neu 0.2.0", Installed("Jarvis.exe"));
        Assert.Equal("neu 0.2.0", Installed("Jarvis.Core.dll"));
        Assert.False(Directory.Exists(Path.Combine(InstallDir, "de")));
        Assert.Equal("alt", File.ReadAllText(Path.Combine(InstallDir + ".old", "Jarvis.Watchdog.exe")));
        Assert.False(Directory.Exists(InstallDir + ".new"));
        Assert.Null(StagedUpdate.TryGetPending(UpdatesDir, V("0.1.0")));
    }

    [Fact]
    public void Install_RejectsHashMismatchAndKeepsOldVersion()
    {
        var staged = StageComplete("0.2.0");
        File.AppendAllText(staged.ZipPath, "angehängt");

        var result = UpdateInstaller.Apply(staged, InstallDir);

        Assert.Equal(InstallOutcome.Discarded, result.Outcome);
        Assert.Equal("alt", Installed("Jarvis.exe"));
        Assert.Null(StagedUpdate.TryGetPending(UpdatesDir, V("0.1.0")));
    }

    [Fact]
    public void Install_RejectsPackageWithoutWatchdog()
    {
        var staged = Stage("0.2.0", "Jarvis.exe");

        var result = UpdateInstaller.Apply(staged, InstallDir);

        Assert.Equal(InstallOutcome.Discarded, result.Outcome);
        Assert.Equal("alt", Installed("Jarvis.Watchdog.exe"));
        Assert.False(Directory.Exists(InstallDir + ".new"));
    }

    [Fact]
    public void Install_RollsBackWhenSwapFails()
    {
        var staged = StageComplete("0.2.0");
        int moves = 0;
        void FailOnFifthMove(string from, string to)
        {
            // Drei Einträge gehen nach .old, der zweite neue scheitert wie an einer gesperrten Datei.
            if (++moves == 5) throw new IOException("gesperrt");
            UpdateInstaller.MoveEntry(from, to);
        }

        var result = UpdateInstaller.Apply(staged, InstallDir, FailOnFifthMove);

        Assert.Equal(InstallOutcome.Postponed, result.Outcome);
        Assert.Equal("alt", Installed("Jarvis.exe"));
        Assert.Equal("alt", Installed(Path.Combine("de", "PresentationCore.resources.dll")));
        Assert.False(File.Exists(Path.Combine(InstallDir, "Jarvis.Core.dll")));
        Assert.False(Directory.Exists(InstallDir + ".new"));
        Assert.NotNull(StagedUpdate.TryGetPending(UpdatesDir, V("0.1.0")));
    }

    [Fact]
    public void Install_RollbackContinuesPastStuckEntry()
    {
        var staged = StageComplete("0.2.0");
        int moves = 0;
        void FailForwardAndFirstMoveBack(string from, string to)
        {
            // Der zweite neue Eintrag ist gesperrt, und der erste lässt sich auch nicht mehr zurückschieben.
            if (++moves is 5 or 6) throw new IOException("gesperrt");
            UpdateInstaller.MoveEntry(from, to);
        }

        var result = UpdateInstaller.Apply(staged, InstallDir, FailForwardAndFirstMoveBack);

        Assert.Equal(InstallOutcome.RollbackIncomplete, result.Outcome);
        // Der zweite Durchgang lief trotzdem: was nicht im Weg steht, ist wieder im Programmordner.
        Assert.Equal("alt", Installed(Path.Combine("de", "PresentationCore.resources.dll")));
        Assert.True(Directory.Exists(InstallDir + ".old"));
        Assert.True(Directory.Exists(InstallDir + ".new"));
        Assert.NotNull(UpdateInstaller.CleanUp(InstallDir));
        Assert.True(Directory.Exists(InstallDir + ".old"));
        Assert.Equal(InstallOutcome.RollbackIncomplete, UpdateInstaller.Apply(staged, InstallDir).Outcome);
        Assert.True(Directory.Exists(InstallDir + ".old"));
    }

    [Fact]
    public void Install_KeepsOldVersionUntilConfirmed()
    {
        UpdateInstaller.Apply(StageComplete("0.2.0"), InstallDir);

        Assert.True(UpdateInstaller.IsUnconfirmed(InstallDir));
        Assert.Null(UpdateInstaller.CleanUp(InstallDir));
        Assert.True(Directory.Exists(InstallDir + ".old"));

        Assert.Null(UpdateInstaller.Confirm(InstallDir));
        Assert.False(UpdateInstaller.IsUnconfirmed(InstallDir));
        Assert.Null(UpdateInstaller.CleanUp(InstallDir));
        Assert.False(Directory.Exists(InstallDir + ".old"));
        Assert.Equal("neu 0.2.0", Installed("Jarvis.exe"));
    }

    [Fact]
    public void RollBack_RestoresOldVersionOfUnconfirmedUpdate()
    {
        UpdateInstaller.Apply(StageComplete("0.2.0"), InstallDir);

        var result = UpdateInstaller.RollBack(InstallDir);

        Assert.Equal(InstallOutcome.RolledBack, result.Outcome);
        Assert.Equal("alt", Installed("Jarvis.exe"));
        Assert.Equal("alt", Installed(Path.Combine("de", "PresentationCore.resources.dll")));
        Assert.False(File.Exists(Path.Combine(InstallDir, "Jarvis.Core.dll")));
        Assert.False(UpdateInstaller.IsUnconfirmed(InstallDir));
        Assert.Null(UpdateInstaller.CleanUp(InstallDir));
        Assert.False(Directory.Exists(InstallDir + ".old"));
        Assert.False(Directory.Exists(InstallDir + ".new"));
    }

    [Fact]
    public void RollBack_RemembersTheVersionThatFailed()
    {
        Assert.Null(UpdateInstaller.FindRejectedVersion(InstallDir));
        UpdateInstaller.Apply(StageComplete("0.2.0"), InstallDir);
        Assert.Null(UpdateInstaller.FindRejectedVersion(InstallDir));

        UpdateInstaller.RollBack(InstallDir);

        Assert.Equal(V("0.2.0"), UpdateInstaller.FindRejectedVersion(InstallDir));
    }

    [Fact]
    public void Pending_IsAppliedOncePerWatchdogRun()
    {
        var pending = new PendingUpdate(UpdatesDir, InstallDir, V("0.1.0"), Log);
        pending.Apply();
        Assert.Equal("alt", Installed("Jarvis.exe"));

        StageComplete("0.2.0");
        pending.Apply();
        Assert.Equal("neu 0.2.0", Installed("Jarvis.exe"));

        StageComplete("0.3.0");
        pending.Apply();
        Assert.Equal("neu 0.2.0", Installed("Jarvis.exe"));

        new PendingUpdate(UpdatesDir, InstallDir, V("0.2.0"), Log).Apply();
        Assert.Equal("neu 0.3.0", Installed("Jarvis.exe"));
    }

    [Fact]
    public void Pending_IsTriedAgainWhenSwappingWasNotPossible()
    {
        var pending = new PendingUpdate(UpdatesDir, InstallDir, V("0.1.0"), Log);
        StageComplete("0.2.0");
        // Eine Datei, wo der Ordner .old hin soll: scheitert überall gleich, eine gesperrte Datei nur unter Windows.
        File.WriteAllText(InstallDir + ".old", "");
        pending.Apply();
        Assert.Equal("alt", Installed("Jarvis.exe"));

        File.Delete(InstallDir + ".old");
        pending.Apply();

        Assert.Equal("neu 0.2.0", Installed("Jarvis.exe"));
    }

    [Fact]
    public void RollBack_WithoutOldVersionChangesNothing()
    {
        var result = UpdateInstaller.RollBack(InstallDir);

        Assert.Equal(InstallOutcome.Postponed, result.Outcome);
        Assert.Equal("alt", Installed("Jarvis.exe"));
    }

    [Fact]
    public void Install_DropsSetupScriptsFromPackage()
    {
        var staged = Stage("0.2.0", "Jarvis.exe", "Jarvis.Watchdog.exe", "setup-jarvis.ps1", "undo-jarvis.ps1", "Autologon64.exe");

        var result = UpdateInstaller.Apply(staged, InstallDir);

        Assert.Equal(InstallOutcome.Installed, result.Outcome);
        Assert.False(File.Exists(Path.Combine(InstallDir, "setup-jarvis.ps1")));
        Assert.False(File.Exists(Path.Combine(InstallDir, "undo-jarvis.ps1")));
        Assert.False(File.Exists(Path.Combine(InstallDir, "Autologon64.exe")));
    }

    [Fact]
    public void Install_CleanUpRemovesOldFolders()
    {
        WriteFiles(InstallDir + ".old", new() { ["Jarvis.exe"] = "älter" });
        WriteFiles(InstallDir + ".new", new() { ["Jarvis.exe"] = "halb" });

        Assert.Null(UpdateInstaller.CleanUp(InstallDir));
        Assert.False(Directory.Exists(InstallDir + ".old"));
        Assert.False(Directory.Exists(InstallDir + ".new"));
        Assert.Equal("alt", Installed("Jarvis.exe"));
    }
}
