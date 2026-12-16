using System;
using System.Collections.Generic;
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

    /// <param name="settingsProblem">Grund, warum settings.json nicht gelesen wurde; der Bericht läuft dann mit Standardwerten.</param>
    /// <returns>Pfad der geschriebenen Datei.</returns>
    public static string Write(AppPaths paths, LibrarySettings settings, string? settingsProblem, FileLog log)
    {
        var recorder = new ProbeRecorder();
        var packages = new PackageSource(problem =>
        {
            log.Write(problem);
            recorder.Record(ProbeOutcome.Failed, problem);
        });
        var scanners = LibraryModule.CreateScanners(
            new RecordingFileSystemReader(new FileSystemReader(), recorder),
            new RecordingRegistryReader(new RegistryReader(), recorder),
            new RecordingPackageSource(packages, recorder),
            SystemFolderLocator.Current(),
            settings);
        var checks = LibraryCheck.Run(scanners, recorder, settings);
        var header = new List<string>
        {
            $"Jarvis {ConsoleVersion.Of(typeof(LibraryCheckReport).Assembly)} · {Environment.OSVersion.VersionString} · Konto {Environment.UserName}",
            $"Geprüft am {DateTime.Now:yyyy-MM-dd HH:mm}",
        };
        if (settingsProblem is not null)
        {
            header.Add(settingsProblem);
            header.Add("Ohne Einstellungen fehlen eigene Einträge und der Pfad zum Ratio Launcher, abgeschaltete Quellen sind nicht markiert.");
        }
        var path = Path.Combine(paths.LogsDirectory, FileName);
        File.WriteAllText(path, LibraryCheck.Format(checks, header));
        return path;
    }
}
