using System;
using System.Windows;
using System.Windows.Media;

namespace Jarvis.App.Controls;

/// <summary>
/// Uhr der oberen Leiste als Ring: Ein cyanfarbener Bogen wächst ab zwölf Uhr mit den Sekunden. Er springt einmal je
/// Sekunde statt zu gleiten, damit die Uhr die Konsole im Leerlauf nicht dauernd zeichnen lässt.
/// </summary>
public sealed class ClockRing : FrameworkElement
{
    public const double Diameter = 44;
    private const double TrackThickness = 1.5;
    private const double ArcThickness = 3;
    private const double SecondsPerTurn = 60;
    private const double FullTurnDegrees = 360;
    private const double HalfTurnDegrees = 180;
    /// <summary>Zwölf Uhr; WPF zählt Winkel ab drei Uhr.</summary>
    private const double StartDegrees = -90;

    private readonly Pen _track;
    private readonly Pen _arc;
    private int _seconds;

    public ClockRing()
    {
        Width = Diameter;
        Height = Diameter;
        IsHitTestVisible = false;
        _track = CreatePen((Brush)Application.Current.FindResource("HudFrameBrush"), TrackThickness);
        _arc = CreatePen(new SolidColorBrush((Color)Application.Current.FindResource("HudCyanColor")), ArcThickness);
    }

    public void Show(DateTime time)
    {
        if (time.Second == _seconds) return;
        _seconds = time.Second;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        var center = new Point(Diameter / 2, Diameter / 2);
        double radius = (Diameter - ArcThickness) / 2;
        drawingContext.DrawEllipse(null, _track, center, radius, radius);
        if (_seconds == 0) return;
        drawingContext.DrawGeometry(null, _arc, CreateArc(center, radius, FullTurnDegrees * _seconds / SecondsPerTurn));
    }

    private static Geometry CreateArc(Point center, double radius, double sweepDegrees)
    {
        var arc = new StreamGeometry();
        using (var figure = arc.Open())
        {
            figure.BeginFigure(GetPointOnRing(center, radius, StartDegrees), isFilled: false, isClosed: false);
            figure.ArcTo(GetPointOnRing(center, radius, StartDegrees + sweepDegrees), new Size(radius, radius), rotationAngle: 0,
                isLargeArc: sweepDegrees > HalfTurnDegrees, SweepDirection.Clockwise, isStroked: true, isSmoothJoin: false);
        }
        arc.Freeze();
        return arc;
    }

    private static Point GetPointOnRing(Point center, double radius, double degrees)
    {
        double angle = double.DegreesToRadians(degrees);
        return new Point(center.X + radius * Math.Cos(angle), center.Y + radius * Math.Sin(angle));
    }

    private static Pen CreatePen(Brush brush, double thickness)
    {
        var pen = new Pen(brush, thickness);
        pen.Freeze();
        return pen;
    }
}
