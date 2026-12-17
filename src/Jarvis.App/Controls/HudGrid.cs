using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Jarvis.App.Shell;

namespace Jarvis.App.Controls;

/// <summary>
/// Raster von Intro und Startbildschirm aus einer Quelle: Beide müssen deckungsgleich liegen, sonst springen die Linien,
/// wenn das Intro über dem Startbildschirm ausblendet. Die Linien gehen durch die Mitte des Intros, weil es sie von dort
/// aus aufzieht.
/// </summary>
internal static class HudGrid
{
    public const double Spacing = 80;

    /// <summary>Je Richtung eine eigene Geometrie, weil das Intro senkrechte und waagrechte Linien getrennt aufzieht.</summary>
    public static StreamGeometry CreateLines(Orientation orientation)
    {
        var lines = new StreamGeometry();
        using (var figures = lines.Open())
        {
            if (orientation == Orientation.Vertical) AddVerticalLines(figures);
            else AddHorizontalLines(figures);
        }
        lines.Freeze();
        return lines;
    }

    private static void AddVerticalLines(StreamGeometryContext figures)
    {
        for (double x = IntroView.CenterX % Spacing; x <= MainWindow.StageWidth; x += Spacing)
        {
            AddLine(figures, new Point(x, 0), new Point(x, MainWindow.StageHeight));
        }
    }

    private static void AddHorizontalLines(StreamGeometryContext figures)
    {
        for (double y = IntroView.CenterY % Spacing; y <= MainWindow.StageHeight; y += Spacing)
        {
            AddLine(figures, new Point(0, y), new Point(MainWindow.StageWidth, y));
        }
    }

    private static void AddLine(StreamGeometryContext figures, Point start, Point end)
    {
        figures.BeginFigure(start, isFilled: false, isClosed: false);
        figures.LineTo(end, isStroked: true, isSmoothJoin: false);
    }
}
