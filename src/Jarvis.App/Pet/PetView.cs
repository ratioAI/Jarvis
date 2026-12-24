using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Jarvis.App.Shell;
using Jarvis.Core.Pet;

namespace Jarvis.App.Pet;

/// <summary>
/// Die Ebene des Haustiers auf der Bühne. Blendet eine Reaktion in die laufende Bewegung ein, indem sie beide Bilder
/// selbst mischt: Zwei Ebenen übereinander machten die halbtransparenten Fellränder für die Dauer des Einblendens dichter.
/// Nimmt keine Eingaben an und liegt unter den Blättern.
/// </summary>
internal sealed class PetView : Canvas
{
    /// <summary>Unterkante der Pfoten; vier Pixel über den Kacheln, damit es auf ihrer Kante zu sitzen scheint.</summary>
    private const double PawLineY = 520;
    private const double ShownHeight = 300;
    private static readonly TimeSpan FadeIn = TimeSpan.FromMilliseconds(180);

    private const int BytesPerPixel = 4;
    private const double Dpi = 96;

    private readonly Image _image = new();
    /// <summary>Liegt hinter dem Haustier: Seine Pfote greift vor den Ball.</summary>
    private readonly Image _ball = new() { Visibility = Visibility.Collapsed };
    private PetManifest? _manifest;
    private PetBox _home;
    private WriteableBitmap? _mixed;
    private byte[] _underPixels = [], _topPixels = [], _mixedPixels = [];

    public PetView()
    {
        IsHitTestVisible = false;
        Focusable = false;
        Visibility = Visibility.Collapsed;
        // Die Bilder sind doppelt so groß wie ihre Darstellung: Bei Full HD ist die Halbierung exakt,
        // bei 4K fällt ein Bildpixel auf ein Bildschirmpixel.
        foreach (var image in new[] { _ball, _image })
        {
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.Linear);
            Children.Add(image);
        }
    }

    /// <summary>Ohne Einblenden (Vorschaubilder).</summary>
    public bool Instant { get; set; }

    public bool IsShowing => Visibility == Visibility.Visible;

    /// <summary>Legt Größe und Lage fest: rechts neben dem Titel, die Pfoten auf der Linie über den Kacheln.</summary>
    public void Place(PetManifest manifest)
    {
        var box = manifest.Place(MainWindow.StageWidth - MainWindow.StageMargin, PawLineY, ShownHeight);
        _manifest = manifest;
        _home = box with { Left = Math.Round(box.Left), Top = Math.Round(box.Top) };
        Put(_image, _home);
    }

    /// <summary>
    /// Zeigt das Bild <paramref name="frame"/>; mit <paramref name="under"/> ist es zum Anteil <paramref name="mix"/>
    /// eingeblendet. <paramref name="ball"/> liefert die Bilder des Balls, solange einer zu sehen ist.
    /// </summary>
    public void Show(PetFrame frame, BitmapSource top, BitmapSource? under, double mix, Func<PetFrame, BitmapSource?> ball)
    {
        if (_manifest is null) return;
        _image.Source = under is null ? top : Blend(top, under, mix);
        Put(_image, _manifest.PlaceFrame(_home, frame));
        if (_manifest.PlaceBall(_home, frame) is var (number, box) && ball(number) is { } rolling)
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

    public void Hide()
    {
        Visibility = Visibility.Collapsed;
        BeginAnimation(OpacityProperty, null);
        // Bild und Puffer loslassen: Sonst hielte die Ebene mehrere dekodierte Bilder fest, während ein Spiel läuft.
        _image.Source = null;
        _ball.Source = null;
        _ball.Visibility = Visibility.Collapsed;
        _mixed = null;
        _underPixels = _topPixels = _mixedPixels = [];
    }

    // Halbe Einheiten sind bei Full HD ganze Bildpunkte der Vorlage: Beim Gehen wandern die Pfoten so nicht gegen den Boden.
    private static void Put(Image image, PetBox box)
    {
        image.Width = box.Width;
        image.Height = box.Height;
        SetLeft(image, Math.Round(box.Left * 2) / 2);
        SetTop(image, Math.Round(box.Top * 2) / 2);
    }

    private BitmapSource Blend(BitmapSource top, BitmapSource under, double mix)
    {
        int width = top.PixelWidth, height = top.PixelHeight;
        bool isSameKind = under.PixelWidth == width && under.PixelHeight == height
            && top.Format == PixelFormats.Pbgra32 && under.Format == PixelFormats.Pbgra32;
        if (!isSameKind) return top;

        int stride = width * BytesPerPixel;
        if (_mixed is null || _mixed.PixelWidth != width || _mixed.PixelHeight != height)
        {
            _mixed = new WriteableBitmap(width, height, Dpi, Dpi, PixelFormats.Pbgra32, null);
            _underPixels = new byte[stride * height];
            _topPixels = new byte[stride * height];
            _mixedPixels = new byte[stride * height];
        }
        under.CopyPixels(_underPixels, stride, 0);
        top.CopyPixels(_topPixels, stride, 0);
        PetBlend.Mix(_underPixels, _topPixels, mix, _mixedPixels);
        _mixed.WritePixels(new Int32Rect(0, 0, width, height), _mixedPixels, stride, 0);
        return _mixed;
    }
}
