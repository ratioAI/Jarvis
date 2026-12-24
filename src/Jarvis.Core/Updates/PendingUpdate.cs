using Jarvis.Core.Diagnostics;

namespace Jarvis.Core.Updates;

/// <summary>
/// Spielt für den Wächter ein, was die Konsole geladen hat. Nur einmal je Lauf des Wächters: Danach läuft er selbst aus
/// dem Ordner .old, und den kann erst ein neu gestarteter Wächter wieder leeren.
/// </summary>
public sealed class PendingUpdate
{
    private readonly string _updatesDirectory;
    private readonly string _installDirectory;
    private readonly ConsoleVersion _installed;
    private readonly FileLog _log;
    private bool _isApplied;

    public PendingUpdate(string updatesDirectory, string installDirectory, ConsoleVersion installed, FileLog log)
    {
        _updatesDirectory = updatesDirectory;
        _installDirectory = installDirectory;
        _installed = installed;
        _log = log;
    }

    /// <summary>Nur rufen, solange keine Konsole läuft; sonst sind ihre Dateien gesperrt.</summary>
    public void Apply()
    {
        if (_isApplied) return;
        try
        {
            if (UpdateInstaller.CleanUp(_installDirectory) is { } problem) _log.Write(problem);
            var staged = StagedUpdate.TryGetPending(_updatesDirectory, _installed);
            if (staged is null) return;
            _log.Write($"Update {staged.Manifest.Version} wird eingespielt");
            var result = UpdateInstaller.Apply(staged, _installDirectory);
            _isApplied = result.Outcome == InstallOutcome.Installed;
            _log.Write(result.Message);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Ein unlesbarer Update-Ordner darf den Start der Konsole nicht verhindern.
            _log.Write($"Update nicht eingespielt: {ex.Message}");
        }
    }
}
