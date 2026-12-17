using Jarvis.Core.Input;

namespace Jarvis.Core.Intro;

/// <summary>
/// Hält Eingaben vom Startbildschirm fern, solange das Intro darüber liegt. Der Startbildschirm ist darunter schon
/// bedienbar, deshalb löste ein durchgelassener Druck unsichtbar etwas aus, etwa einen Spielstart.
/// </summary>
public sealed class IntroGate
{
    private bool _hasSkipped;

    /// <summary>Liegt das Intro gerade über dem Startbildschirm?</summary>
    public bool IsActive { get; private set; }

    /// <summary>A, B oder Home wurde gedrückt; kommt einmal je Intro, weitere Drücke ändern am Überspringen nichts.</summary>
    public event Action? SkipRequested;

    public void Begin()
    {
        IsActive = true;
        _hasSkipped = false;
    }

    /// <summary>
    /// Schluckt während des Intros jede Aktion. Nur A, B und Home überspringen, damit ein Wackeln am Stick beim
    /// Einschalten des Controllers das Intro nicht abbricht.
    /// </summary>
    public bool TryConsume(UiAction action)
    {
        if (!IsActive) return false;
        if (IsSkipAction(action) && !_hasSkipped)
        {
            _hasSkipped = true;
            SkipRequested?.Invoke();
        }
        return true;
    }

    public void Finish() => IsActive = false;

    private static bool IsSkipAction(UiAction action) => action is UiAction.Confirm or UiAction.Back or UiAction.Home;
}
