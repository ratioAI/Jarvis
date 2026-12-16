using System;
using System.IO;
using Jarvis.App.Windows;
using Jarvis.Core.Diagnostics;
using Jarvis.Core.Library;
using Jarvis.Core.Settings;
using Jarvis.Core.Updates;

namespace Jarvis.App.Services;

/// <summary>„Jarvis.exe --bibliothek-pruefen“: zeigt als Textdatei, wo jeder Launcher gesucht wurde und was dort lag.</summary>
internal static class LibraryCheckReport
{
    public const string Argument = "--bibliothek-pruefen";
    private const string FileName = "bibliothek-pruefung.txt";

    /// <returns>Pfad der geschriebenen Datei.</returns>
    public static string Write(AppPaths paths, LibrarySettings settings, FileLog log)
    {
        var recorder = new ProbeRecorder();
        var scanners = LibraryModule.CreateScanners(
            new RecordingFileSystemReader(new FileSystemReader(), recorder),
            new RecordingRegistryReader(new RegistryReader(), recorder),
            new RecordingPackageSource(new PackageSource(log), recorder),
            SystemFolderLocator.Current(),
            settings);
        var checks = LibraryCheck.Run(scanners, recorder, settings);
        string[] header =
        [
            $"Jarvis {ConsoleVersion.Of(typeof(LibraryCheckReport).Assembly)} · {Environment.OSVersion.VersionString} · Konto {Environment.UserName}",
            $"Geprüft am {DateTime.Now:yyyy-MM-dd HH:mm}",
        ];
        var path = Path.Combine(paths.LogsDirectory, FileName);
        File.WriteAllText(path, LibraryCheck.Format(checks, header));
        return path;
    }
}
