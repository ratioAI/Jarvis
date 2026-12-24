using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Jarvis.Core.Intro;

namespace Jarvis.App.Controls;

/// <summary>
/// Das Zimmer, solange beim Start die Lichter spielen: unten die Aufnahme bei Nacht, darüber die mit ruhigem Licht und
/// jedes Licht für sich als leuchtende Schicht. Deckt das Zimmer des gewählten Aussehens ab, bis das Spiel vorbei ist.
/// </summary>
internal sealed class RoomLights : Canvas
{
    private const string Assets = "/Jarvis;component/Assets/Room/";
    private const double Dpi = 96;
    private const int BytesPerPixel = 4;
    /// <summary>Reihenfolge der Aufnahmen: Nacht, ruhiges Licht, danach jedes Licht für sich.</summary>
    private const int CalmLayer = 1, FirstCircuitLayer = 2;

    private readonly Image _calm;
    /// <summary>In der Reihenfolge von <see cref="LightCircuit"/>.</summary>
    private readonly Image[] _circuits;

    /// <param name="images">Aufnahmen aus <see cref="LoadImages"/>.</param>
    public RoomLights(IReadOnlyList<BitmapSource> images, Size size)
    {
        var layers = images.Select(image => new Image { Source = image, Width = size.Width, Height = size.Height, Stretch = Stretch.Fill }).ToArray();
        foreach (var layer in layers) Children.Add(layer);
        _calm = layers[CalmLayer];
        _circuits = layers[FirstCircuitLayer..];
    }

    /// <summary>Lädt Nacht, ruhiges Licht und jedes einzelne Licht. Dauert einige hundert Millisekunden und darf in jedem Thread laufen.</summary>
    public static IReadOnlyList<BitmapSource> LoadImages()
    {
        string[] circuits = [.. Enum.GetValues<LightCircuit>().Select(circuit => $"{Assets}Lights/{FileOf(circuit)}.jpg")];
        return [.. new[] { Assets + "Lights/night.jpg", Assets + "evening.jpg" }.Concat(circuits)
            .AsParallel().AsOrdered()
            .Select((file, i) => i < FirstCircuitLayer ? LoadPhoto(file) : LoadGlow(file))];
    }

    public void Render(IntroFrame frame)
    {
        Show(this, 1 - frame.Settled);
        Show(_calm, frame.RoomLight);
        for (int i = 0; i < _circuits.Length; i++) Show(_circuits[i], frame.Lights[i]);
    }

    /// <summary>WPF zeichnet auch, was ganz durchsichtig ist; was aus ist, bleibt deshalb ganz weg.</summary>
    private static void Show(UIElement layer, double opacity)
    {
        layer.Opacity = opacity;
        layer.Visibility = opacity > 0 ? Visibility.Visible : Visibility.Hidden;
    }

    private static string FileOf(LightCircuit circuit) => circuit switch
    {
        LightCircuit.Tree => "tree",
        LightCircuit.TreeBlue => "tree-blue",
        LightCircuit.Garland => "garland",
        LightCircuit.GarlandColored => "garland-colored",
        LightCircuit.Window => "window",
        LightCircuit.CatTree => "cat-tree",
        LightCircuit.Stars => "stars",
        LightCircuit.Bench => "bench",
        LightCircuit.Lantern => "lantern",
        _ => throw new ArgumentOutOfRangeException(nameof(circuit), circuit, null),
    };

    private static BitmapSource LoadPhoto(string file)
    {
        using var stream = Application.GetResourceStream(new Uri(file, UriKind.Relative)).Stream;
        return BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
    }

    private static BitmapSource LoadGlow(string file)
    {
        var photo = new FormatConvertedBitmap(LoadPhoto(file), PixelFormats.Bgra32, null, 0);
        int stride = photo.PixelWidth * BytesPerPixel;
        var pixels = new byte[stride * photo.PixelHeight];
        photo.CopyPixels(pixels, stride, 0);
        Glow.FromPhoto(pixels);
        var glow = BitmapSource.Create(photo.PixelWidth, photo.PixelHeight, Dpi, Dpi, PixelFormats.Pbgra32, null, pixels, stride);
        glow.Freeze();
        return glow;
    }
}
