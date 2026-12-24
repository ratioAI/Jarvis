namespace Jarvis.Core.Updates;

/// <summary>Was die Konsole gerade tut; daraus folgt, ob ein Download oder ein Neustart jetzt stören würde.</summary>
/// <param name="IsBrowserOpen">Seine Tabs bleiben auch im Hintergrund offen und wären nach einem Neustart weg.</param>
public readonly record struct UpdateSituation(bool IsGameRunning, bool IsStreaming, bool IsBrowserOpen, bool IsHomeInFront, TimeSpan SinceInput);

public enum UpdateStep
{
    Wait,
    Check,
    Download,
    /// <summary>Die Konsole beendet sich; der Wächter spielt das Update ein und startet sie wieder.</summary>
    Restart,
}

/// <summary>Entscheidet, was für automatische Updates als Nächstes zu tun ist. Ohne Uhr und Oberfläche, damit alle Fristen prüfbar sind.</summary>
public sealed class UpdatePlan
{
    /// <summary>Direkt nach der Anmeldung ist das Netz oft noch nicht da, und der Startbildschirm soll zuerst kommen.</summary>
    public static readonly TimeSpan FirstCheckDelay = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan CheckInterval = TimeSpan.FromHours(2);
    /// <summary>Ohne Antwort von GitHub, etwa weil das WLAN nach dem Aufwachen noch fehlt.</summary>
    public static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(5);
    /// <summary>Kürzer als die kleinste Zeit bis „Bildschirm aus“ (5 Minuten), damit der Neustart vor dem Abschalten kommt.</summary>
    public static readonly TimeSpan QuietBeforeRestart = TimeSpan.FromMinutes(3);

    private readonly bool _mayRestart;
    private readonly ConsoleVersion? _rejected;
    private DateTimeOffset _nextCheck;

    /// <param name="mayRestart">false, wenn ein Neustart nichts brächte; ein geladenes Update wartet dann auf die nächste Anmeldung.</param>
    /// <param name="rejected">Version, die der Wächter schon einmal zurückgenommen hat; sie kommt nur noch von Hand.</param>
    public UpdatePlan(DateTimeOffset start, bool mayRestart, ConsoleVersion? rejected)
    {
        _nextCheck = start + FirstCheckDelay;
        _mayRestart = mayRestart;
        _rejected = rejected;
    }

    public bool IsRejected(ConsoleVersion version) => version == _rejected;

    /// <param name="offered">Version, die geladen werden kann; sonst null.</param>
    /// <param name="isStaged">Ein Update ist geladen und wartet auf den Wächter.</param>
    public UpdateStep Next(DateTimeOffset now, ConsoleVersion? offered, bool isStaged, UpdateSituation situation)
    {
        if (isStaged) return _mayRestart && IsUnused(situation) ? UpdateStep.Restart : UpdateStep.Wait;
        if (IsCheckDue(now)) return UpdateStep.Check;
        if (offered is not { } version || IsRejected(version)) return UpdateStep.Wait;
        return situation.IsGameRunning || situation.IsStreaming ? UpdateStep.Wait : UpdateStep.Download;
    }

    /// <param name="isAnswered">false, wenn GitHub nicht erreichbar war.</param>
    public void CheckFinished(DateTimeOffset now, bool isAnswered) =>
        _nextCheck = now + (isAnswered ? CheckInterval : RetryDelay);

    /// <summary>Liegt der Termin weiter weg als ein ganzer Abstand, wurde die Uhr zurückgestellt.</summary>
    private bool IsCheckDue(DateTimeOffset now) => now >= _nextCheck || _nextCheck - now > CheckInterval;

    private static bool IsUnused(UpdateSituation situation) =>
        situation is { IsHomeInFront: true, IsGameRunning: false, IsStreaming: false, IsBrowserOpen: false }
        && situation.SinceInput >= QuietBeforeRestart;
}
