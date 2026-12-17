using System;
using System.Collections.Generic;
using System.Windows;
using Jarvis.App.Services;
using Jarvis.Core.Input;
using Jarvis.Core.Intro;
using Jarvis.Core.Sound;

namespace Jarvis.App.Shell;

/// <summary>
/// Verteilt Aktionen: während des Intros nur an das Intro, Home sonst immer an das Overlay, sonst an das oberste modale
/// Element (Overlay, Tastatur), dann an das Blatt oder die Seite. Läuft ein Spiel im Vordergrund, zählt nur Home.
/// </summary>
public sealed class InputRouter
{
    private readonly ConsoleContext _context;
    private readonly Window _window;
    private readonly List<IActionHandler> _modal = [];

    public InputRouter(ConsoleContext context, Window window)
    {
        _context = context;
        _window = window;
        context.Pads.ActionPressed += (_, action, _) => Dispatch(action);
    }

    /// <summary>Jede Eingabe, auch eine ignorierte; für Leerlauf und Bildschirm-aus.</summary>
    public event Action? AnyInput;

    /// <summary>Hält Eingaben vom Startbildschirm fern, solange das Intro darüber liegt.</summary>
    public IntroGate Intro { get; } = new();

    /// <summary>Oberstes modales Element, das gerade die Eingaben bekommt; null = Seite oder Blatt.</summary>
    public IActionHandler? TopModal => _modal.Count > 0 ? _modal[^1] : null;

    public void PushModal(IActionHandler handler)
    {
        _modal.Remove(handler);
        _modal.Add(handler);
    }

    public void RemoveModal(IActionHandler handler) => _modal.Remove(handler);

    public void Dispatch(UiAction action)
    {
        AnyInput?.Invoke();
        if (Intro.TryConsume(action)) return;
        if (action == UiAction.Home)
        {
            _context.HomePressed();
            return;
        }

        var handler = TopModal;
        if (handler is null)
        {
            if (!_window.IsActive && !_context.IsDemo) return;
            handler = (IActionHandler?)_context.Navigator.CurrentSheet ?? _context.Navigator.CurrentPage;
        }
        if (handler is null) return;
        if (handler.HandleAction(action)) PlayFeedback(action);
    }

    private void PlayFeedback(UiAction action)
    {
        var sound = action switch
        {
            _ when action.IsDirection() => UiSound.Move,
            UiAction.Back => UiSound.Back,
            _ => UiSound.Confirm,
        };
        _context.Sounds.Play(sound);
    }
}
