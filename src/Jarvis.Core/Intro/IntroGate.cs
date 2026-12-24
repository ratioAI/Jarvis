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

    /// <summary>Eine Taste wurde gedrückt; kommt einmal je Intro, weitere Drücke ändern am Überspringen nichts.</summary>
    public event Action? SkipRequested;

    public void Begin()
    {
        IsActive = true;
        _hasSkipped = false;
    }

    /// <summary>
    /// Schluckt während des Intros jede Aktion. Jede Taste überspringt, nur Richtungen nicht: Ein Wackeln am Stick beim
    /// Einschalten des Controllers soll das Intro nicht abbrechen.
    /// </summary>
    public bool TryConsume(UiAction action)
    {
        if (!IsActive) return false;
        if (!action.IsDirection() && !_hasSkipped)
        {
            _hasSkipped = true;
            SkipRequested?.Invoke();
        }
        return true;
    }

    public void Finish() => IsActive = false;
}
