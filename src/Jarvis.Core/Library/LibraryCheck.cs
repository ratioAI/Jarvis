using System.Text;
using Jarvis.Core.Settings;

namespace Jarvis.Core.Library;

/// <summary>Ergebnis einer Quelle: was der Scanner gesucht und gefunden hat, vor dem Zusammenführen doppelter Spiele.</summary>
public sealed record SourceCheck(
    GameSource Source,
    bool IsEnabled,
    IReadOnlyList<Probe> Probes,
    IReadOnlyList<GameEntry> Games,
    IReadOnlyList<string> Problems,
    string? Failure);

/// <summary>
/// Bibliotheksprüfung für den echten PC: führt jeden Scanner aus, auch abgeschaltete Quellen, und schreibt mit,
/// welche Pfade und Registry-Schlüssel er gelesen hat. So zeigt sich, wo ein Launcher anders liegt als erwartet.
/// </summary>
public static class LibraryCheck
{
    /// <summary>
    /// Der Xbox-Scanner fragt bei jedem Store-Paket nach einer Datei, die meist fehlt; so viele ✗-Zeilen je Quelle
    /// reichen zum Prüfen. Gefundenes und Lesefehler stehen immer vollständig im Bericht.
    /// </summary>
    public const int MaxMissingProbesPerSource = 40;

    /// <param name="scanners">Scanner, die über <paramref name="recorder"/> mitschreibende Leser bekommen haben.</param>
    public static IReadOnlyList<SourceCheck> Run(IEnumerable<ILibraryScanner> scanners, ProbeRecorder recorder, LibrarySettings settings)
    {
        var checks = new List<SourceCheck>();
        foreach (var scanner in scanners)
        {
            recorder.Clear();
            var problems = new List<ScanProblem>();
            var games = new List<GameEntry>();
            string? failure = null;
            try
            {
                games.AddRange(scanner.Scan(problems));
            }
            catch (Exception ex)
            {
                // Auch ein Programmierfehler soll im Bericht stehen, statt die Prüfung der übrigen Quellen zu verhindern.
                failure = $"{ex.GetType().Name}: {ex.Message}";
            }
            checks.Add(new SourceCheck(scanner.Source, settings.IsEnabled(scanner.Source), recorder.Probes.ToList(), games,
                problems.Select(problem => problem.Message).ToList(), failure));
        }
        return checks;
    }

    /// <param name="header">Zeilen über dem Bericht, z. B. Version, Windows und Konto.</param>
    public static string Format(IReadOnlyList<SourceCheck> checks, IEnumerable<string> header)
    {
        var text = new StringBuilder();
        text.AppendLine("Jarvis – Bibliotheksprüfung");
        foreach (var line in header) text.AppendLine(line);
        text.AppendLine($"Gefunden: {GameCount(checks.Sum(check => check.Games.Count))}, je Quelle, mit abgeschalteten Quellen und vor dem Zusammenführen doppelter Einträge.");
        text.AppendLine("✓ vorhanden · ✗ fehlt oder kein Zugriff · ! Lesefehler");

        foreach (var check in checks)
        {
            text.AppendLine();
            text.AppendLine(Heading(check));
            AppendProbes(text, check.Probes);
            if (check.Failure is not null) text.AppendLine($"  ! Quelle abgebrochen: {check.Failure}");
            foreach (var problem in check.Problems) text.AppendLine($"  ! {problem}");
            foreach (var game in check.Games.OrderBy(game => game.Title, StringComparer.CurrentCultureIgnoreCase))
                text.AppendLine($"  • {game.Title} · {game.Launch.Target}");
        }
        return text.ToString();
    }

    /// <summary>Alle Abfragen in ihrer Reihenfolge, von den fehlenden nur die ersten.</summary>
    private static void AppendProbes(StringBuilder text, IReadOnlyList<Probe> probes)
    {
        int missing = 0;
        foreach (var probe in probes)
        {
            if (probe.Outcome == ProbeOutcome.Missing)
            {
                missing++;
                if (missing > MaxMissingProbesPerSource) continue;
            }
            text.AppendLine($"  {Marker(probe.Outcome)} {probe.Text}");
        }
        if (missing > MaxMissingProbesPerSource) text.AppendLine($"  … und {missing - MaxMissingProbesPerSource} weitere fehlende Abfragen");
    }

    private static string Heading(SourceCheck check)
    {
        var state = check.IsEnabled ? "" : " (in den Einstellungen aus)";
        return $"{GameMeta.SourceLabel(check.Source)}{state}: {GameCount(check.Games.Count)}";
    }

    private static string GameCount(int count) => count == 1 ? "1 Spiel" : $"{count} Spiele";

    private static char Marker(ProbeOutcome outcome) => outcome switch
    {
        ProbeOutcome.Found => '✓',
        ProbeOutcome.Missing => '✗',
        _ => '!',
    };
}
