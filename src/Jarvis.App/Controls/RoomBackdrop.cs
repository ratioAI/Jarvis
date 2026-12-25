using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Jarvis.App.Shell;

namespace Jarvis.App.Controls;

/// <summary>
/// Hintergrund der Bühne: ein Katzenzimmer, auf dem Startbildschirm klar zu sehen, hinter Listen und Einstellungen
/// weichgezeichnet. Dort färbt das Bild der gewählten Kachel es wie ein Schimmer und blendet bei jedem Wechsel über.
/// </summary>
public sealed class RoomBackdrop : Canvas
{
    /// <summary>Hier stehen im Zimmer die Pfoten des Haustiers; darunter beginnen die Reihen.</summary>
    public const double PawLineY = 534;
    public static readonly Duration FadeDuration = TimeSpan.FromMilliseconds(300);
    private static readonly Duration RoomFade = TimeSpan.FromMilliseconds(180);

    /// <summary>
    /// Lage der Aufnahme auf der Bühne. Sie reicht über deren Rand, damit die Kamerafahrt des Starts nicht ins Leere sieht,
    /// und ist mit der Kamera der Haustierbilder gerechnet: Nur an dieser Stelle steht es richtig auf dem Boden.
    /// </summary>
    private static readonly Rect RoomArea = new(-60, -40, 2300, 1120);

    /// <summary>Reicht rundum über den Titel hinaus, weil der Schatten zu den Rändern hin ausläuft.</summary>
    private static readonly Rect TitleShade = new(-320, 90, 1500, 390);
    private const double RowsShadeTop = PawLineY - 40;

    private const double ImageOpacity = 0.12;
    private const byte TintAlpha = 0x1E;
    /// <summary>Kleines Bild reicht: Es wird ohnehin unscharf, und das spart Speicher und Zeit.</summary>
    private const int DecodeWidth = 480;
    private const double BlurRadius = 60;
    /// <summary>Der Weichzeichner läuft am Bildrand ins Durchsichtige; dieser Rand liegt außerhalb der Bühne.</summary>
    private const double BlurMargin = 80;

    private readonly Image _front = CreateLayer();
    private readonly Image _back = CreateLayer();
    private readonly Rectangle _tint = new() { Width = MainWindow.StageWidth, Height = MainWindow.StageHeight, Opacity = 0 };
    /// <summary>Hier liegt, was das Haustier auf den Boden wirft: über den Lichtern des Starts, unter Schatten und Reihen.</summary>
    private readonly Canvas _floor = new();
    /// <summary>Weiche Aufnahme unter einem Schleier; liegt über der klaren und deckt sie außerhalb des Startbildschirms ab.</summary>
    private readonly Canvas _quietRoom = new();
    private readonly Canvas _homeShades = new() { Opacity = 0 };
    /// <summary>Eigene Ebene, damit der Start die Schatten zeigen kann, ohne deren Überblenden zu stören.</summary>
    private readonly Canvas _shadeLayer = new();
    private string? _currentKey;
    private bool _isClear;

    public RoomBackdrop()
    {
        IsHitTestVisible = false;
        AddRoom(this, "RoomImage");
        Children.Add(_floor);
        AddRoom(_quietRoom, "RoomSoftImage");
        AddShade(_quietRoom, "RoomVeilBrush", RoomArea);
        _quietRoom.Children.Add(_tint);
        // Zwischengespeichert rechnet WPF den Weichzeichner nur neu, wenn Bild oder Deckkraft sich ändern, und nicht bei
        // jedem Frame, in dem sich darüber etwas bewegt.
        var images = new Canvas { CacheMode = new BitmapCache() };
        images.Children.Add(_back);
        images.Children.Add(_front);
        _quietRoom.Children.Add(images);
        Children.Add(_quietRoom);
        AddShade(_homeShades, "RoomTitleShadeBrush", TitleShade);
        AddShade(_homeShades, "RoomRowsShadeBrush", new Rect(RoomArea.Left, RowsShadeTop, RoomArea.Width, RoomArea.Bottom - RowsShadeTop));
        _shadeLayer.Children.Add(_homeShades);
        Children.Add(_shadeLayer);
    }

    /// <summary>Ohne Überblenden (Vorschaubilder).</summary>
    public bool Instant { get; set; }

    /// <summary>Schatten hinter Titel und Reihen; beim Start kommen sie erst mit dem Startbildschirm.</summary>
    public double ShadeOpacity { get => _shadeLayer.Opacity; set => _shadeLayer.Opacity = value; }

    /// <summary>Legt die einzeln geschalteten Lichter des Starts genau auf das Zimmer.</summary>
    internal RoomLights AddLights(IReadOnlyList<BitmapSource> images)
    {
        var lights = new RoomLights(images, RoomArea.Size);
        SetLeft(lights, RoomArea.Left);
        SetTop(lights, RoomArea.Top);
        Children.Insert(Children.IndexOf(_floor), lights);
        return lights;
    }

    public void AddToFloor(UIElement element) => _floor.Children.Add(element);

    internal void RemoveLights(RoomLights lights) => Children.Remove(lights);

    /// <summary>Klar zu sehen ist das Zimmer nur auf dem Startbildschirm; hinter Listen und Einstellungen lenkte es vom Text ab.</summary>
    public void ShowRoom(bool isClear)
    {
        if (isClear == _isClear) return;
        _isClear = isClear;
        _quietRoom.Visibility = Visibility.Visible;
        // WPF zeichnet auch, was ganz durchsichtig ist; danach bleibt das unscharfe Zimmer deshalb ganz weg.
        Fade(_quietRoom, isClear ? 0 : 1, RoomFade, whenDone: () => _quietRoom.Visibility = _isClear ? Visibility.Hidden : Visibility.Visible);
        Fade(_homeShades, isClear ? 1 : 0, RoomFade);
    }

    /// <summary>Zeigt ein Bild oder, ohne Bild, einen Farbschleier aus dem erzeugten Cover.</summary>
    public async void Show(string? imagePath, string? seed)
    {
        string key = imagePath ?? "seed:" + seed;
        if (key == _currentKey) return;
        _currentKey = key;

        ImageSource? image = string.IsNullOrEmpty(imagePath) ? null : await Task.Run(() => Load(imagePath));
        if (_currentKey != key) return;

        double seen = _front.Opacity;
        _back.Source = _front.Source;
        _front.Source = image;
        Fade(_front, image is null ? 0 : ImageOpacity, FadeDuration, from: 0);
        Fade(_back, 0, FadeDuration, from: seen);

        if (image is null && !string.IsNullOrEmpty(seed))
        {
            _tint.Fill = new SolidColorBrush(CoverArt.ColorsFor(seed).From.WithAlpha(TintAlpha));
            Fade(_tint, 1, FadeDuration);
        }
        else
        {
            Fade(_tint, 0, FadeDuration);
        }
    }

    /// <param name="from">Ohne Angabe beginnt es bei dem, was gerade zu sehen ist.</param>
    private void Fade(UIElement element, double to, Duration duration, double? from = null, Action? whenDone = null)
    {
        if (Instant)
        {
            element.BeginAnimation(OpacityProperty, null);
            element.Opacity = to;
            whenDone?.Invoke();
            return;
        }
        var fade = new DoubleAnimation { From = from, To = to, Duration = duration };
        fade.Completed += (_, _) => whenDone?.Invoke();
        element.BeginAnimation(OpacityProperty, fade);
    }

    private static void AddRoom(Canvas layer, string imageKey)
    {
        var room = new Image { Width = RoomArea.Width, Height = RoomArea.Height, Stretch = Stretch.Fill };
        room.SetResourceReference(Image.SourceProperty, imageKey);
        layer.Place(room, RoomArea.Left, RoomArea.Top);
    }

    private static void AddShade(Canvas layer, string brushKey, Rect area)
    {
        var shade = new Rectangle { Width = area.Width, Height = area.Height };
        shade.SetResourceReference(Shape.FillProperty, brushKey);
        layer.Place(shade, area.Left, area.Top);
    }

    private static Image CreateLayer()
    {
        var layer = new Image
        {
            Width = MainWindow.StageWidth + 2 * BlurMargin,
            Height = MainWindow.StageHeight + 2 * BlurMargin,
            Stretch = Stretch.UniformToFill,
            Opacity = 0,
            Effect = new BlurEffect { Radius = BlurRadius, KernelType = KernelType.Gaussian, RenderingBias = RenderingBias.Performance },
        };
        SetLeft(layer, -BlurMargin);
        SetTop(layer, -BlurMargin);
        return layer;
    }

    private static ImageSource? Load(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.UriSource = new Uri(path, UriKind.Absolute);
            bitmap.DecodePixelWidth = DecodeWidth;
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or UnauthorizedAccessException or FileFormatException)
        {
            return null;
        }
    }
}
