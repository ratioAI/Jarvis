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
    /// <summary>Uninstall-Schlüssel haben Hunderte Einträge; mehr Abfragen je Quelle macht den Bericht unlesbar.</summary>
    public const int MaxProbesPerSource = 80;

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
        text.AppendLine($"Gefunden: {checks.Sum(check => check.Games.Count)} Spiele, je Quelle vor dem Zusammenführen doppelter Einträge.");
        text.AppendLine("✓ vorhanden · ✗ fehlt · ! Lesefehler");

        foreach (var check in checks)
        {
            text.AppendLine();
            text.AppendLine(Heading(check));
            foreach (var probe in check.Probes.Take(MaxProbesPerSource)) text.AppendLine($"  {Marker(probe.Outcome)} {probe.Text}");
            if (check.Probes.Count > MaxProbesPerSource)
                text.AppendLine($"  … und {check.Probes.Count - MaxProbesPerSource} weitere Abfragen");
            if (check.Failure is not null) text.AppendLine($"  ! Quelle abgebrochen: {check.Failure}");
            foreach (var problem in check.Problems) text.AppendLine($"  ! {problem}");
            foreach (var game in check.Games.OrderBy(game => game.Title, StringComparer.CurrentCultureIgnoreCase))
                text.AppendLine($"  • {game.Title} · {game.Launch.Target}");
        }
        return text.ToString();
    }

    private static string Heading(SourceCheck check)
    {
        var name = check.Source switch
        {
            GameSource.Extra => "Feste Programme",
            GameSource.Manual => "Eigene Einträge",
            _ => GameMeta.SourceName(check.Source),
        };
        var state = check.IsEnabled ? "" : " (in den Einstellungen aus)";
        return $"{name}{state}: {check.Games.Count} {(check.Games.Count == 1 ? "Spiel" : "Spiele")}";
    }

    private static char Marker(ProbeOutcome outcome) => outcome switch
    {
        ProbeOutcome.Found => '✓',
        ProbeOutcome.Missing => '✗',
        _ => '!',
    };
}
