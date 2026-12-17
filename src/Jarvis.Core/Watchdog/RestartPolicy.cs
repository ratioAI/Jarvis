namespace Jarvis.Core.Watchdog;

/// <summary>
/// Wie lange der Wächter nach dem Ende der Konsole wartet. Normal startet er sie sofort wieder; stürzt sie in kurzer
/// Zeit immer wieder ab, wartet er länger, damit eine kaputte Version den PC nicht mit Neustarts auslastet.
/// </summary>
public sealed class RestartPolicy
{
    public const int MaxQuickExits = 5;
    /// <summary>
    /// Kennzeichnet jeden Start nach dem ersten. Die Konsole zeigt dann kein Intro, weil sie nach einem Absturz oder
    /// dem Zurückholen der alten Version schnell wieder bedienbar sein soll.
    /// </summary>
    public const string RestartArgument = "--neustart";
    public static readonly TimeSpan NormalDelay = TimeSpan.FromSeconds(1);
    public static readonly TimeSpan BackoffDelay = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(2);

    private readonly Queue<DateTimeOffset> _exits = new();
    private bool _hasExited;

    public void RecordExit(DateTimeOffset now)
    {
        _hasExited = true;
        _exits.Enqueue(now);
        Forget(now);
    }

    public TimeSpan NextDelay(DateTimeOffset now)
    {
        Forget(now);
        return _exits.Count > MaxQuickExits ? BackoffDelay : NormalDelay;
    }

    /// <summary>Der erste Start bleibt ohne Argument; alte Enden vergisst nur die Zählung der Abstürze.</summary>
    public IReadOnlyList<string> GetNextStartArguments() => _hasExited ? [RestartArgument] : [];

    private void Forget(DateTimeOffset now)
    {
        while (_exits.Count > 0 && now - _exits.Peek() > Window) _exits.Dequeue();
    }
}
