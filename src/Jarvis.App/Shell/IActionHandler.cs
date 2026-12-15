using System;
using System.Collections.Generic;
using Jarvis.App.Controls;
using Jarvis.Core.Input;

namespace Jarvis.App.Shell;

/// <summary>Alles, was Controller-Aktionen entgegennimmt: Seiten, Blätter, Overlay, Tastatur.</summary>
public interface IActionHandler
{
    /// <returns>true, wenn die Aktion etwas bewirkt hat (dann gibt es einen Klang).</returns>
    bool HandleAction(UiAction action);

    IReadOnlyList<Hint> Hints { get; }

    /// <summary>Die Hinweise haben sich geändert, z. B. weil der Fokus auf eine andere Art Element gewechselt ist.</summary>
    event Action? HintsChanged;
}
