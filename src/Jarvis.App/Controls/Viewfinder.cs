using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace Jarvis.App.Controls;

/// <summary>
/// Der Fokus „Sucher“: vier Eckklammern, die dem fokussierten Element folgen. Sie gleiten weich hinterher,
/// statt zu springen, und folgen auch Kacheln, die gerade in eine Reihe hineinrollen.
/// </summary>
public sealed class Viewfinder : FrameworkElement
{
    public const double Outset = 10;
    public const double BracketLength = 26;
    public const double Thickness = 4;
    /// <summary>Zeitkonstante der Nachführung; nach etwa drei davon sitzt der Sucher.</summary>
    public const double FollowSeconds = 0.045;
    /// <summary>Kleines Leuchten in Cyan; es liegt nur auf den vier Ecken, weil der Sucher sonst nichts zeichnet.</summary>
    private const double GlowRadius = 12;
    private const double GlowOpacity = 0.7;

    /// <summary>Elemente mit diesem Wert bekommen den Sucher; Listen und Tasten zeigen den Fokus selbst.</summary>
    public static readonly DependencyProperty IsTargetProperty = DependencyProperty.RegisterAttached(
        "IsTarget", typeof(bool), typeof(Viewfinder), new FrameworkPropertyMetadata(false));

    public static bool GetIsTarget(DependencyObject element) => (bool)element.GetValue(IsTargetProperty);
    public static void SetIsTarget(DependencyObject element, bool value) => element.SetValue(IsTargetProperty, value);

    private readonly Pen _pen;
    private FrameworkElement? _stage;
    private FrameworkElement? _target;
    private Rect _frame = Rect.Empty;
    private TimeSpan _lastFrameTime;
    private double _opacityTarget;

    public Viewfinder()
    {
        IsHitTestVisible = false;
        var brush = (Brush)Application.Current.FindResource("AccentBrush");
        _pen = new Pen(brush, Thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        _pen.Freeze();
        Effect = new DropShadowEffect
        {
            Color = (Color)Application.Current.FindResource("AccentColor"),
            BlurRadius = GlowRadius,
            ShadowDepth = 0,
            Opacity = GlowOpacity,
        };
        Opacity = 0;
    }

    /// <summary>Ohne Nachführen: der Sucher sitzt sofort (Vorschaubilder, „Bewegung reduzieren“).</summary>
    public bool Instant { get; set; }

    /// <summary>Beobachtet den Tastaturfokus innerhalb der Bühne.</summary>
    public void Attach(FrameworkElement stage)
    {
        _stage = stage;
        stage.AddHandler(Keyboard.GotKeyboardFocusEvent, new KeyboardFocusChangedEventHandler((_, e) => Follow(e.NewFocus)), handledEventsToo: true);
        CompositionTarget.Rendering += OnRendering;
    }

    public void Follow(IInputElement? element)
    {
        _target = element is FrameworkElement fe && GetIsTarget(fe) ? fe : null;
        _opacityTarget = _target is null ? 0 : 1;
        if (_target is not null && (Instant || _frame.IsEmpty)) _frame = TargetRect() ?? Rect.Empty;
        if (Instant)
        {
            Opacity = _opacityTarget;
            InvalidateVisual();
        }
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime;
        double dt = _lastFrameTime == TimeSpan.Zero ? 0.016 : Math.Clamp((now - _lastFrameTime).TotalSeconds, 0, 0.1);
        _lastFrameTime = now;
        double blend = Instant ? 1 : 1 - Math.Exp(-dt / FollowSeconds);

        if (Math.Abs(Opacity - _opacityTarget) > 0.01) Opacity += (_opacityTarget - Opacity) * blend;
        else Opacity = _opacityTarget;

        if (_target is null || TargetRect() is not { } goal) return;
        var next = _frame.IsEmpty ? goal : Lerp(_frame, goal, blend);
        if (next == _frame) return;
        _frame = next;
        InvalidateVisual();
    }

    private Rect? TargetRect()
    {
        if (_target is null || _stage is null || !_target.IsVisible || !_stage.IsAncestorOf(_target)) return null;
        var bounds = _target.TransformToAncestor(_stage).TransformBounds(new Rect(_target.RenderSize));
        bounds.Inflate(Outset, Outset);
        return bounds;
    }

    private static Rect Lerp(Rect from, Rect to, double t)
    {
        static double L(double a, double b, double t) => Math.Abs(b - a) < 0.25 ? b : a + (b - a) * t;
        return new Rect(L(from.X, to.X, t), L(from.Y, to.Y, t), Math.Max(0, L(from.Width, to.Width, t)), Math.Max(0, L(from.Height, to.Height, t)));
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (_frame.IsEmpty) return;
        double l = Math.Min(BracketLength, Math.Min(_frame.Width, _frame.Height) / 3);
        dc.DrawGeometry(null, _pen, CreateCorners(_frame, l));
    }

    /// <summary>Die vier Eckwinkel eines Rahmens in einer Geometrie; die feinen Ecken der Kacheln haben dieselbe Form.</summary>
    public static Geometry CreateCorners(Rect frame, double length)
    {
        var geometry = new StreamGeometry();
        using (var figures = geometry.Open())
        {
            AddCorner(figures, frame.TopLeft, length, 1, 1);
            AddCorner(figures, frame.TopRight, length, -1, 1);
            AddCorner(figures, frame.BottomLeft, length, 1, -1);
            AddCorner(figures, frame.BottomRight, length, -1, -1);
        }
        geometry.Freeze();
        return geometry;
    }

    private static void AddCorner(StreamGeometryContext figures, Point corner, double length, int directionX, int directionY)
    {
        figures.BeginFigure(new Point(corner.X, corner.Y + directionY * length), isFilled: false, isClosed: false);
        figures.LineTo(corner, isStroked: true, isSmoothJoin: true);
        figures.LineTo(new Point(corner.X + directionX * length, corner.Y), isStroked: true, isSmoothJoin: true);
    }
}
