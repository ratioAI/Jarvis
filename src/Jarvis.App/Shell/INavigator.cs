using System;
using System.Windows.Controls;

namespace Jarvis.App.Shell;

public enum ToastKind
{
    Info,
    Success,
    Warning,
    Error,
}

/// <summary>Seitenwechsel, Blätter und kurze Meldungen.</summary>
public interface INavigator
{
    ConsolePage? CurrentPage { get; }
    ConsoleSheet? CurrentSheet { get; }

    void Navigate(ConsolePage page);

    /// <summary>Zur vorigen Seite; false auf dem Startbildschirm.</summary>
    bool Back();

    /// <summary>Zurück zum Startbildschirm, alle Seiten dazwischen werden verworfen.</summary>
    void GoHome();

    void ShowSheet(ConsoleSheet sheet);
    void CloseSheet();

    void ShowToast(string text, string? glyph = null, ToastKind kind = ToastKind.Info);

    /// <summary>Eine Meldung erscheint; der Wert sagt, wie lange sie zu sehen ist. Kommt auf dem UI-Thread.</summary>
    event Action<TimeSpan>? ToastShown;

    /// <summary>Schimmer an der Wand: Bild der gewählten Kachel oder, ohne Bild, die Farbe ihres erzeugten Covers.</summary>
    void SetAmbient(string? imagePath, string? seed);

    /// <summary>Fläche außerhalb der skalierten Bühne für HWND-Inhalte wie WebView2.</summary>
    Grid NativeLayer { get; }

    /// <summary>Faktor von Entwurfspixeln (1920×1080) zu Fensterpixeln.</summary>
    double StageScale { get; }

    /// <summary>Hinweise neu anzeigen (nach Wechsel der Tastenbelegung oder des Controllers).</summary>
    void RefreshHints();
}
