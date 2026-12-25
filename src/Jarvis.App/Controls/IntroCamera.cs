using System.Windows;
using System.Windows.Media;
using Jarvis.App.Shell;
using Jarvis.Core.Intro;

namespace Jarvis.App.Controls;

/// <summary>
/// Kamera des Starts: Sie zeigt still das Zimmer mit allen Lichtern und fährt am Ende zum Startbildschirm. Zimmer und
/// Haustier hängen an derselben Ansicht und bleiben deshalb beieinander.
/// </summary>
internal sealed class IntroCamera
{
    // Beide Ausschnitte liegen ganz in der Aufnahme des Zimmers, also auch jeder Ausschnitt auf dem Weg dazwischen.
    private static readonly Rect WholeRoom = Frame(330, -36, 1560);
    private static readonly Rect Home = Frame(0, 0, MainWindow.StageWidth);

    private readonly MatrixTransform _view = new();

    public Transform View => _view;

    /// <param name="flight">0 das Zimmer mit allen Lichtern, 1 der Startbildschirm.</param>
    public void MoveTo(double flight)
    {
        var shown = Mix(WholeRoom, Home, flight);
        double zoom = MainWindow.StageWidth / shown.Width;
        _view.Matrix = new Matrix(zoom, 0, 0, zoom, -shown.Left * zoom, -shown.Top * zoom);
    }

    /// <summary>Ausschnitt der Bühne im Seitenverhältnis des Bildschirms.</summary>
    private static Rect Frame(double left, double top, double width) =>
        new(left, top, width, width * MainWindow.StageHeight / MainWindow.StageWidth);

    private static Rect Mix(Rect from, Rect to, double share) =>
        Frame(Ease.Mix(from.Left, to.Left, share), Ease.Mix(from.Top, to.Top, share), Ease.Mix(from.Width, to.Width, share));
}
