using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Jarvis.App.Shell;

namespace Jarvis.App.Controls;

/// <summary>
/// HUD-Kulisse hinter dem Startbildschirm: ein feines Raster und eine Scanlinie, die regelmäßig langsam von oben nach
/// unten zieht. Zwischen zwei Durchgängen läuft keine Animation, damit die Konsole im Leerlauf nicht ständig zeichnet.
/// </summary>
public sealed class HudBackdrop : Canvas
{
    private const double GridSpacing = 80;
    /// <summary>Wie das Raster des Intros durch dessen Mitte, damit die Linien beim Übergang nicht springen.</summary>
    private const double GridOriginY = 520;
    private const double GridThickness = 1;
    private const double GridOpacity = 0.06;

    private static readonly TimeSpan ScanInterval = TimeSpan.FromSeconds(8);
    private static readonly Duration ScanDuration = TimeSpan.FromSeconds(4);
    private const double ScanCoreHeight = 2;
    /// <summary>Der Schweif liegt über der Linie, weil sie nach unten zieht; so wirkt sie wie ein abtastender Strahl.</summary>
    private const double ScanTrailHeight = 120;
    private const double ScanHeight = ScanTrailHeight + ScanCoreHeight;
    private const byte ScanTrailAlpha = 0x14;
    private const byte ScanCoreAlpha = 0x40;

    private readonly DispatcherTimer _scanTimer = new() { Interval = ScanInterval };
    private readonly TranslateTransform _scanShift = new(0, -ScanHeight);

    /// <param name="hasScanLine">Bei „Bewegung reduzieren“ bleibt nur das ruhige Raster.</param>
    public HudBackdrop(bool hasScanLine)
    {
        Width = MainWindow.StageWidth;
        Height = MainWindow.StageHeight;
        ClipToBounds = true;
        IsHitTestVisible = false;
        var cyan = (Color)Application.Current.FindResource("HudCyanColor");
        Children.Add(CreateGrid(cyan));
        if (!hasScanLine) return;

        Children.Add(new Rectangle { Width = MainWindow.StageWidth, Height = ScanHeight, Fill = CreateScanFill(cyan), RenderTransform = _scanShift });
        _scanTimer.Tick += (_, _) => SweepScanLine();
        Loaded += (_, _) => _scanTimer.Start();
        Unloaded += (_, _) => _scanTimer.Stop();
    }

    /// <summary>Nur im aktiven Fenster: Läuft ein Spiel davor, soll die Konsole keine Grafikzeit für Dekoration brauchen.</summary>
    private void SweepScanLine()
    {
        if (Window.GetWindow(this) is not { IsActive: true }) return;
        _scanShift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-ScanHeight, MainWindow.StageHeight, ScanDuration));
    }

    private static Path CreateGrid(Color cyan)
    {
        var lines = new StreamGeometry();
        using (var drawing = lines.Open())
        {
            for (double x = 0; x <= MainWindow.StageWidth; x += GridSpacing)
            {
                drawing.BeginFigure(new Point(x, 0), isFilled: false, isClosed: false);
                drawing.LineTo(new Point(x, MainWindow.StageHeight), isStroked: true, isSmoothJoin: false);
            }
            for (double y = GridOriginY % GridSpacing; y <= MainWindow.StageHeight; y += GridSpacing)
            {
                drawing.BeginFigure(new Point(0, y), isFilled: false, isClosed: false);
                drawing.LineTo(new Point(MainWindow.StageWidth, y), isStroked: true, isSmoothJoin: false);
            }
        }
        lines.Freeze();
        var stroke = new SolidColorBrush(cyan) { Opacity = GridOpacity };
        stroke.Freeze();
        return new Path { Data = lines, Stroke = stroke, StrokeThickness = GridThickness };
    }

    /// <summary>Von durchsichtig über den schwachen Schweif zur hellen Linie an der Unterkante.</summary>
    private static Brush CreateScanFill(Color cyan)
    {
        double coreStart = ScanTrailHeight / ScanHeight;
        var fill = new LinearGradientBrush(new GradientStopCollection
        {
            new(CreateTint(cyan, 0), 0),
            new(CreateTint(cyan, ScanTrailAlpha), coreStart),
            new(CreateTint(cyan, ScanCoreAlpha), coreStart),
            new(CreateTint(cyan, ScanCoreAlpha), 1),
        }, new Point(0, 0), new Point(0, 1));
        fill.Freeze();
        return fill;
    }

    private static Color CreateTint(Color color, byte alpha) => Color.FromArgb(alpha, color.R, color.G, color.B);
}
