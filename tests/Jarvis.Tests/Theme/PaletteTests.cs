using System.Globalization;
using System.Xml.Linq;

namespace Jarvis.Tests.Theme;

/// <summary>Prüft die Farbdateien der Oberfläche als XML, weil die Tests auch ohne Windows laufen und kein WPF laden können.</summary>
public class PaletteTests
{
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";
    private const string Dark = "Colors.xaml";
    private const string Light = "Colors.Light.xaml";
    /// <summary>WCAG-Grenze für normalen Text.</summary>
    private const double Readable = 4.5;

    [Fact]
    public void BothLooks_DefineTheSameKeys()
    {
        // Fehlte in einer Fassung ein Schlüssel, bliebe nach dem Umschalten ein Element ohne Farbe.
        Assert.Equal(KeysOf(Dark), KeysOf(Light));
    }

    [Theory]
    [InlineData(Dark)]
    [InlineData(Light)]
    public void Text_IsReadableOnEveryGround(string file)
    {
        var palette = ReadBrushes(file);
        foreach (string text in new[] { "TextBrush", "TextDimBrush" })
        {
            foreach (string ground in new[] { "WallBrush", "SurfaceBrush", "SurfaceHighBrush", "SheetBrush" })
                AssertReadable(palette, text, ground);
        }
    }

    [Theory]
    [InlineData(Dark)]
    [InlineData(Light)]
    public void FilledButtons_KeepTheirTextReadable(string file)
    {
        var palette = ReadBrushes(file);
        AssertReadable(palette, "OnAccentBrush", "AccentBrush");
        AssertReadable(palette, "OnAccentBrush", "CoralBrush");
    }

    [Theory]
    [InlineData(Dark)]
    [InlineData(Light)]
    public void StateColors_AreReadableOnWallAndSheet(string file)
    {
        var palette = ReadBrushes(file);
        foreach (string state in new[] { "MintBrush", "AmberBrush", "CoralBrush" })
        {
            foreach (string ground in new[] { "WallBrush", "SurfaceBrush", "SheetBrush" }) AssertReadable(palette, state, ground);
        }
    }

    [Theory]
    [InlineData(Dark)]
    [InlineData(Light)]
    public void Palette_IsWarmInsteadOfGray(string file)
    {
        // Flächen und Schrift gehören zu Holz und Stoff im Zimmer; reines Grau wirkte darauf wie ein Fremdkörper.
        var palette = ReadBrushes(file);
        foreach (string key in new[] { "WallBrush", "SurfaceBrush", "SurfaceHighBrush", "SheetBrush", "LineBrush", "TextBrush", "TextDimBrush", "AccentBrush" })
        {
            var (r, g, b) = palette[key];
            Assert.True(r >= g && g >= b, $"{file}: {key} ist nicht warm");
            Assert.True(r - b >= 0x0C, $"{file}: {key} ist grau");
        }
    }

    private static void AssertReadable(Dictionary<string, (int R, int G, int B)> palette, string text, string ground)
    {
        double contrast = Contrast(palette[text], palette[ground]);
        Assert.True(contrast >= Readable, $"{text} auf {ground}: Kontrast {contrast:0.0}");
    }

    private static List<string> KeysOf(string file) =>
        [.. Elements(file).Select(element => (string)element.Attribute(Xaml + "Key")!).Order(StringComparer.Ordinal)];

    private static Dictionary<string, (int R, int G, int B)> ReadBrushes(string file)
    {
        var colors = Elements(file).Where(e => e.Name.LocalName == "Color").ToDictionary(KeyOf, e => e.Value.Trim());
        return Elements(file).Where(e => e.Name.LocalName == "SolidColorBrush").ToDictionary(KeyOf, e =>
        {
            string color = (string)e.Attribute("Color")!;
            return ParseRgb(color.StartsWith('{') ? colors[color["{StaticResource ".Length..^1]] : color);
        });
    }

    private static string KeyOf(XElement element) => (string)element.Attribute(Xaml + "Key")!;

    private static IEnumerable<XElement> Elements(string file) =>
        XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Theme", file)).Root!.Elements();

    /// <summary>Liest #RRGGBB und #AARRGGBB; die Deckkraft zählt für diese Prüfungen nicht.</summary>
    private static (int R, int G, int B) ParseRgb(string color)
    {
        int rgb = int.Parse(color[^6..], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return (rgb >> 16, (rgb >> 8) & 0xFF, rgb & 0xFF);
    }

    private static double Contrast((int R, int G, int B) first, (int R, int G, int B) second)
    {
        double a = Luminance(first), b = Luminance(second);
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    private static double Luminance((int R, int G, int B) color) =>
        0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);

    private static double Linear(int channel)
    {
        double share = channel / 255.0;
        return share <= 0.04045 ? share / 12.92 : Math.Pow((share + 0.055) / 1.055, 2.4);
    }
}
