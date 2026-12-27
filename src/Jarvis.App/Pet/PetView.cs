using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Jarvis.App.Controls;
using Jarvis.App.Shell;
using Jarvis.Core.Pet;

namespace Jarvis.App.Pet;

/// <summary>
/// Die Ebene des Haustiers auf der Bühne: über der Seite, damit es am Titel vorbeilaufen kann, aber unter den Blättern.
/// Die Grafikkarte zeichnet es zwischen zwei Bildern und im Licht der Lichterketten (<see cref="PetEffect"/>). Kann sie das
/// nicht, mischt und beleuchtet diese Ebene die einzelnen Bilder selbst (<see cref="PetBlend"/>).
/// </summary>
internal sealed class PetView : Canvas
{
    private const double ShownHeight = 360;
    /// <summary>Rechter Rand des Bilds; das sitzende Tier ist damit mitten vor dem Fenster.</summary>
    private const double RightEdge = 1809;
    /// <summary>Tiefer reichen weder Fell noch Ball; darunter kommt nur noch, was der Boden davon zeigt.</summary>
    private const double FloorTop = RoomBackdrop.PawLineY + 23;
    private static readonly TimeSpan FadeIn = TimeSpan.FromMilliseconds(180);
    /// <summary>So oft folgt das Fell dem Lichterspiel; jedes Mal werden alle Bildpunkte neu gerechnet.</summary>
    private static readonly TimeSpan LightInterval = TimeSpan.FromMilliseconds(30);
    /// <summary>Ohne eigene Lichtkarte trifft das Licht das ganze Bild gleich, von allen Seiten ein Viertel.</summary>
    private static readonly BitmapSource EvenLight = CreateEvenLight();

    private const int BytesPerPixel = 4;
    private const double Dpi = 96;

    private readonly Image _image = new();
    /// <summary>Hier zeichnet die Grafikkarte; dann bleibt <see cref="_image"/> leer.</summary>
    private readonly Rectangle _motion = new() { Fill = Brushes.Transparent, Visibility = Visibility.Collapsed };
    private readonly PetEffect _effect = new();
    /// <summary>Liegt hinter dem Haustier: Seine Pfote greift vor den Ball.</summary>
    private readonly Image _ball = new() { Visibility = Visibility.Collapsed };
    private PetManifest? _manifest;
    private PetBox _home;
    private WriteableBitmap? _mixed;
    private byte[] _underPixels = [], _topPixels = [], _mixedPixels = [], _litPixels = [];
    /// <summary>Was gerade zu sehen ist, damit neues Licht darauf fallen kann.</summary>
    private (PetImage Top, PetImage? Under, double Mix)? _shown;
    /// <summary>Welche Bilder die Grafikkarte gerade hat.</summary>
    private (PetImage Top, PetImage? Under, PetImage? Next, PetImage? Before)? _loaded;
    private bool _isShaderBroken;
    private PetLight _light = PetLight.Calm;
    private long _litAt;

    public PetView()
    {
        IsHitTestVisible = false;
        Focusable = false;
        Visibility = Visibility.Collapsed;
        // Auf ganze Bildpunkte gerundet, rutschten die Pfoten beim Gehen gegen den Boden.
        UseLayoutRounding = false;
        foreach (var image in new[] { _ball, _image })
        {
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.Linear);
            Children.Add(image);
            Floor.Children.Add(Repeat(image));
        }
        _motion.Effect = _effect;
        Children.Add(_motion);
        var copy = new Rectangle { Fill = Brushes.Transparent, Effect = _effect };
        Follow(copy, _motion, WidthProperty, HeightProperty, LeftProperty, TopProperty, VisibilityProperty);
        Floor.Children.Add(copy);
        PixelShader.InvalidPixelShaderEncountered += (_, _) => _isShaderBroken = true;
        Follow(Floor, this, VisibilityProperty, OpacityProperty);
        Clip = CutAt(new Rect(new Point(-MainWindow.StageWidth, -MainWindow.StageHeight), new Point(2 * MainWindow.StageWidth, FloorTop)));
        Floor.Clip = CutAt(new Rect(new Point(-MainWindow.StageWidth, FloorTop), new Point(2 * MainWindow.StageWidth, 2 * MainWindow.StageHeight)));
    }

    /// <summary>
    /// Der untere Teil derselben Bilder: Schatten und Spiegelung auf dem Boden. Er gehört ins Zimmer, sonst läge er auf
    /// den Kacheln der Reihen.
    /// </summary>
    public Canvas Floor { get; } = new() { UseLayoutRounding = false };

    /// <summary>Ohne Einblenden (Vorschaubilder).</summary>
    public bool Instant { get; set; }

    public bool IsShowing => Visibility == Visibility.Visible;

    /// <summary>Es bewegt sich auch zwischen zwei Bildern; dafür muss <see cref="Show"/> bei jedem Zeichnen kommen.</summary>
    public bool IsSmooth => !Instant && !_isShaderBroken && PetEffect.IsSupported;

    /// <summary>Seine Bilder sind bei Tageslicht aufgenommen.</summary>
    public bool IsInDaylight => _manifest?.Look == PetManifest.DayLook;

    /// <summary>Legt Größe und Lage fest: rechts neben dem Titel, die Pfoten auf dem Teppich.</summary>
    public void Place(PetManifest manifest)
    {
        var box = manifest.Place(RightEdge, RoomBackdrop.PawLineY, ShownHeight);
        _manifest = manifest;
        _home = box with { Left = Math.Round(box.Left), Top = Math.Round(box.Top) };
        Put(_image, _home);
    }

    /// <summary>
    /// Zeigt <paramref name="picture"/>, sobald sein Bild geladen ist; bis dahin bleibt stehen, was zu sehen ist.
    /// <paramref name="find"/> liefert die geladenen Bilder.
    /// </summary>
    public void Show(PetPicture picture, Func<PetFrame, PetImage?> find)
    {
        if (_manifest is null || find(picture.Frame) is not { } top) return;
        var under = picture.Under is { } below ? find(below) : null;
        bool isSmooth = IsSmooth;
        _motion.Visibility = isSmooth ? Visibility.Visible : Visibility.Collapsed;
        _image.Visibility = isSmooth ? Visibility.Collapsed : Visibility.Visible;
        if (isSmooth) Move(picture, top, under, find);
        else if (_shown != (top, under, picture.Mix))
        {
            _shown = (top, under, picture.Mix);
            Paint();
        }
        Put(_image, _manifest.PlaceFrame(_home, picture.Frame));
        if (_manifest.PlaceBall(_home, picture.Frame) is var (number, box) && find(number)?.Picture is { } rolling)
        {
            _ball.Source = rolling;
            Put(_ball, box);
            _ball.Visibility = Visibility.Visible;
        }
        else _ball.Visibility = Visibility.Collapsed;
        if (IsShowing) return;

        Visibility = Visibility.Visible;
        if (Instant) return;
        BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, FadeIn));
    }

    /// <summary>Beim Start liegt es erst fast im Dunkeln, dann spielen die Lichterketten auf seinem Fell.</summary>
    public void Illuminate(PetLight light)
    {
        if (light == _light) return;
        _light = light;
        _effect.Illuminate(light);
        if (_shown is null) return;
        if (light == PetLight.Calm || Instant || Stopwatch.GetElapsedTime(_litAt) >= LightInterval) Paint();
    }

    public void Hide()
    {
        Visibility = Visibility.Collapsed;
        BeginAnimation(OpacityProperty, null);
        // Bild und Puffer loslassen: Sonst hielte die Ebene mehrere dekodierte Bilder fest, während ein Spiel läuft.
        _image.Source = null;
        _ball.Source = null;
        _ball.Visibility = Visibility.Collapsed;
        _effect.Here = _effect.Next = _effect.Under = _effect.HereLight = _effect.NextLight = _effect.Motion = null;
        _effect.MotionBefore = _effect.MotionAfter = null;
        _loaded = null;
        _shown = null;
        _mixed = null;
        _underPixels = _topPixels = _mixedPixels = _litPixels = [];
    }

    private static Image Repeat(Image original)
    {
        var copy = new Image();
        RenderOptions.SetBitmapScalingMode(copy, BitmapScalingMode.Linear);
        Follow(copy, original, Image.SourceProperty, WidthProperty, HeightProperty, LeftProperty, TopProperty, VisibilityProperty);
        return copy;
    }

    private static void Follow(FrameworkElement copy, FrameworkElement original, params DependencyProperty[] properties)
    {
        foreach (var property in properties)
            copy.SetBinding(property, new Binding { Source = original, Path = new PropertyPath(property) });
    }

    private static RectangleGeometry CutAt(Rect area)
    {
        var cut = new RectangleGeometry(area);
        cut.Freeze();
        return cut;
    }

    private static void Put(FrameworkElement element, PetBox box)
    {
        element.Width = box.Width;
        element.Height = box.Height;
        SetLeft(element, box.Left);
        SetTop(element, box.Top);
    }

    /// <summary>Stellt die Grafikkarte auf den Augenblick zwischen <paramref name="top"/> und dem nächsten Bild ein.</summary>
    private void Move(PetPicture picture, PetImage top, PetImage? under, Func<PetFrame, PetImage?> find)
    {
        var manifest = _manifest!;
        var next = picture.Next is { } coming ? find(coming) : null;
        bool isMoving = next is not null && top.MotionMap is not null;
        var frameBefore = isMoving ? manifest.FindPrevious(picture.Frame) : null;
        var frameAfter = isMoving ? manifest.FindNext(picture.Next!.Value) : null;
        var before = frameBefore is { } earlier ? find(earlier) : null;
        double shift = manifest.ShiftOf(picture.Frame), width = manifest.Width, height = manifest.Height;
        double nextShift = isMoving ? manifest.ShiftOf(picture.Next!.Value) - shift : 0;
        double underShift = under is null ? 0 : manifest.ShiftOf(picture.Under!.Value) - shift;
        double range = isMoving ? RangeOf(picture.Frame) : 0;

        // So groß, dass beide Bilder hineinpassen, und mit ganzzahligen Kanten: Auf halben Bildpunkten verrutschte WPF den
        // Ausschnitt, und unterwegs ruckte das Tier bei jedem Bild.
        double scale = _home.Width / width, origin = _home.Left + shift * scale;
        double left = Math.Floor(origin + Math.Min(0, nextShift) * scale), right = Math.Ceiling(origin + (width + Math.Max(0, nextShift)) * scale);
        double bottom = Math.Ceiling(_home.Top + height * scale);
        Put(_motion, new PetBox(left, _home.Top, right - left, bottom - _home.Top));
        var area = new Rect((left - origin) / scale, 0, (right - left) / scale, (bottom - _home.Top) / scale);

        if (_loaded != (top, under, next, before))
        {
            _loaded = (top, under, next, before);
            _effect.Here = Paper(top.Picture);
            _effect.Next = Paper((next ?? top).Picture);
            _effect.Under = Paper((under ?? top).Picture);
            _effect.HereLight = Paper(top.LightMap ?? EvenLight);
            _effect.NextLight = Paper((next ?? top).LightMap ?? EvenLight);
            _effect.Motion = Paper(top.MotionMap ?? EvenLight);
            _effect.MotionBefore = Paper(before?.MotionMap ?? EvenLight);
            _effect.MotionAfter = Paper(next?.MotionMap ?? EvenLight);
        }
        _effect.Arrange(area, new Size(width, height), nextShift, underShift);
        _effect.MoveTo(isMoving ? picture.Progress : 0, range, under is null ? 1 : picture.Mix);
        _effect.Connect(
            StepRange(frameBefore, before), frameAfter is null ? 0 : StepRange(picture.Next, next),
            frameBefore is { } from ? shift - manifest.ShiftOf(from) : 0,
            frameAfter is { } to ? manifest.ShiftOf(to) - manifest.ShiftOf(picture.Next!.Value) : 0);
    }

    private double RangeOf(PetFrame frame) => _manifest!.Find(frame.Clip)!.Motion![frame.Number - 1];

    /// <summary>Voller Ausschlag der Bewegungskarte eines benachbarten Schritts, wie <see cref="PetEffect.Connect"/> ihn erwartet.</summary>
    private double StepRange(PetFrame? frame, PetImage? image) => frame is not { } step ? 0 : image?.MotionMap is null ? -1 : RangeOf(step);

    private static ImageBrush Paper(BitmapSource image)
    {
        var brush = new ImageBrush(image);
        brush.Freeze();
        return brush;
    }

    private static BitmapSource CreateEvenLight()
    {
        var image = BitmapSource.Create(1, 1, Dpi, Dpi, PixelFormats.Pbgra32, null, new byte[] { 64, 64, 64, byte.MaxValue }, BytesPerPixel);
        image.Freeze();
        return image;
    }

    private void Paint()
    {
        if (_shown is not var (top, under, mix)) return;
        bool isRelit = _light != PetLight.Calm;
        if (under is null && !isRelit)
        {
            _image.Source = top.Picture;
            return;
        }

        int width = top.Picture.PixelWidth, height = top.Picture.PixelHeight, stride = width * BytesPerPixel;
        if (_mixed is null)
        {
            _mixed = new WriteableBitmap(width, height, Dpi, Dpi, PixelFormats.Pbgra32, null);
            _underPixels = new byte[stride * height];
            _topPixels = new byte[stride * height];
            _mixedPixels = new byte[stride * height];
            _litPixels = new byte[stride * height];
        }
        top.Picture.CopyPixels(_topPixels, stride, 0);
        byte[] pixels = _topPixels;
        if (under is not null)
        {
            under.Picture.CopyPixels(_underPixels, stride, 0);
            PetBlend.Mix(_underPixels, _topPixels, mix, _mixedPixels);
            pixels = _mixedPixels;
        }
        if (isRelit)
        {
            var map = top.LightMap ?? EvenLight;
            var mapPixels = new byte[map.PixelWidth * map.PixelHeight * BytesPerPixel];
            map.CopyPixels(mapPixels, map.PixelWidth * BytesPerPixel, 0);
            PetBlend.Relight(pixels, width, height, mapPixels, map.PixelWidth, map.PixelHeight, _light, _litPixels);
            pixels = _litPixels;
            _litAt = Stopwatch.GetTimestamp();
        }
        _mixed.WritePixels(new Int32Rect(0, 0, width, height), pixels, stride, 0);
        _image.Source = _mixed;
    }
}
