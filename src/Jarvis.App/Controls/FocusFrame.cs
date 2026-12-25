using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Jarvis.App.Controls;

/// <summary>
/// Rahmen um die gewählte Kachel. Er gleitet weich hinterher, statt zu springen, und folgt auch Kacheln, die gerade in
/// eine Reihe hineinrollen.
/// </summary>
public sealed class FocusFrame : FrameworkElement
{
    /// <summary>Von der Kachelkante bis zur Mitte des Strichs; dazwischen bleiben sechs Pixel frei.</summary>
    public const double Outset = 8;
    public const double Thickness = 4;
    /// <summary>Rundung der Kachel plus Abstand, damit der Zwischenraum auch in den Ecken gleich breit bleibt.</summary>
    private const double CornerRadius = 26;
    /// <summary>Zeitkonstante der Nachführung; nach etwa drei davon sitzt der Rahmen.</summary>
    public const double FollowSeconds = 0.045;

    /// <summary>Elemente mit diesem Wert bekommen den Rahmen; Listen und Tasten zeigen den Fokus selbst.</summary>
    public static readonly DependencyProperty IsTargetProperty = DependencyProperty.RegisterAttached(
        "IsTarget", typeof(bool), typeof(FocusFrame), new FrameworkPropertyMetadata(false));

    /// <summary>Als Eigenschaft statt fester Farbe, damit der Rahmen beim Umschalten der Farbfassung mitwechselt.</summary>
    private static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        "Stroke", typeof(Brush), typeof(FocusFrame), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static bool GetIsTarget(DependencyObject element) => (bool)element.GetValue(IsTargetProperty);
    public static void SetIsTarget(DependencyObject element, bool value) => element.SetValue(IsTargetProperty, value);

    private FrameworkElement? _stage;
    private FrameworkElement? _target;
    private Rect _frame = Rect.Empty;
    private TimeSpan _lastFrameTime;
    private double _opacityTarget;

    public FocusFrame()
    {
        IsHitTestVisible = false;
        SetResourceReference(StrokeProperty, "AccentBrush");
        Opacity = 0;
    }

    /// <summary>Ohne Nachführen: der Rahmen sitzt sofort (Vorschaubilder, „Bewegung reduzieren“).</summary>
    public bool Instant { get; set; }

    /// <summary>Beobachtet den Tastaturfokus innerhalb der Bühne.</summary>
    public void Attach(FrameworkElement stage)
    {
        _stage = stage;
        stage.AddHandler(Keyboard.GotKeyboardFocusEvent, new KeyboardFocusChangedEventHandler((_, e) => Follow(e.NewFocus)), handledEventsToo: true);
        // Nur solange es zu sehen ist: Das Home-Overlay bleibt nach dem Schließen verborgen erhalten.
        IsVisibleChanged += (_, _) => Watch(IsVisible);
        Watch(IsVisible);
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

    private void Watch(bool isVisible)
    {
        CompositionTarget.Rendering -= OnRendering;
        if (isVisible) CompositionTarget.Rendering += OnRendering;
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
        dc.DrawRoundedRectangle(null, new Pen((Brush)GetValue(StrokeProperty), Thickness), _frame, CornerRadius, CornerRadius);
    }
}
