using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Jarvis.App.Controls;

/// <summary>
/// Erzeugtes Cover für Einträge ohne Bild: gedeckter Verlauf und eine schlichte Form, beide nach dem Titel gewählt, der
/// Titel unten links. Gleicher Titel ergibt immer dasselbe Cover.
/// </summary>
public sealed class CoverArt : FrameworkElement
{
    private static readonly (Color From, Color To)[] Palette =
    [
        (Rgb(0x4F6660), Rgb(0x26332F)),
        (Rgb(0x6D6A78), Rgb(0x34323B)),
        (Rgb(0x8C6F52), Rgb(0x46382A)),
        (Rgb(0x66735A), Rgb(0x333A2D)),
        (Rgb(0x506878), Rgb(0x28343C)),
        (Rgb(0x8A5A4A), Rgb(0x452D25)),
        (Rgb(0x5F6472), Rgb(0x2F3239)),
        (Rgb(0x7C7A5C), Rgb(0x3E3D2E)),
        (Rgb(0x5D5668), Rgb(0x2E2B34)),
    ];

    /// <summary>Kreis mit Hügel, Welle, Bausteine, Berge; gezeichnet für 200×300 und auf jede Kachel gestreckt.</summary>
    private static readonly Geometry[] Motifs =
    [
        Geometry.Parse("M92,96 A58,58 0 1 1 208,96 A58,58 0 1 1 92,96 Z M0,210 Q90,150 200,220 V300 H0 Z"),
        Geometry.Parse("M0,150 Q60,110 110,150 T200,140 V300 H0 Z"),
        Geometry.Parse("M30,60 H94 V124 H30 Z M102,92 H166 V156 H102 Z M62,164 H126 V228 H62 Z"),
        Geometry.Parse("M0,240 L70,110 L112,186 L142,140 L200,226 V300 H0 Z"),
    ];
    private static readonly Size MotifSize = new(200, 300);
    private static readonly Brush MotifBrush = Frozen(new SolidColorBrush(Color.FromArgb(0x21, 255, 255, 255)));

    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(CoverArt), new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SeedProperty = DependencyProperty.Register(
        nameof(Seed), typeof(string), typeof(CoverArt), new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty GlyphProperty = DependencyProperty.Register(
        nameof(Glyph), typeof(string), typeof(CoverArt), new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));

    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }

    /// <summary>Bestimmt die Farben; leer = Titel.</summary>
    public string Seed { get => (string)GetValue(SeedProperty); set => SetValue(SeedProperty, value); }

    /// <summary>Kleines Symbol oben links, z. B. die Quelle.</summary>
    public string Glyph { get => (string)GetValue(GlyphProperty); set => SetValue(GlyphProperty, value); }

    /// <summary>Farbpaar zu einem Text; auch für das Umgebungslicht von Einträgen ohne Bild.</summary>
    public static (Color From, Color To) ColorsFor(string seed) => Palette[StableHash(seed) % Palette.Length];

    protected override void OnRender(DrawingContext dc)
    {
        var size = RenderSize;
        if (size.Width <= 0 || size.Height <= 0) return;
        string seed = string.IsNullOrEmpty(Seed) ? Title ?? "" : Seed;
        int hash = StableHash(seed);
        var (from, to) = Palette[hash % Palette.Length];

        var rect = new Rect(size);
        dc.DrawRectangle(new LinearGradientBrush(from, to, new Point(0, 0), new Point(0.4, 1)), null, rect);
        DrawMotif(dc, size, hash);
        DrawGlyph(dc);
        DrawTitle(dc, size);
    }

    /// <summary>Gleichmäßig vergrößert und beschnitten: Auf breiten Kacheln bleibt der Kreis ein Kreis.</summary>
    private static void DrawMotif(DrawingContext dc, Size size, int hash)
    {
        double scale = Math.Max(size.Width / MotifSize.Width, size.Height / MotifSize.Height);
        dc.PushClip(new RectangleGeometry(new Rect(size)));
        dc.PushTransform(new TranslateTransform((size.Width - MotifSize.Width * scale) / 2, (size.Height - MotifSize.Height * scale) / 2));
        dc.PushTransform(new ScaleTransform(scale, scale));
        dc.DrawGeometry(MotifBrush, null, Motifs[(hash >> 8) % Motifs.Length]);
        dc.Pop();
        dc.Pop();
        dc.Pop();
    }

    private void DrawGlyph(DrawingContext dc)
    {
        if (string.IsNullOrEmpty(Glyph)) return;
        var text = Format(Glyph, (FontFamily)FindResource("IconFont"), 20, FontWeights.Normal, Color.FromArgb(190, 255, 255, 255));
        dc.DrawText(text, new Point(16, 16));
    }

    private void DrawTitle(DrawingContext dc, Size size)
    {
        if (string.IsNullOrWhiteSpace(Title)) return;
        double fontSize = size.Width < 220 ? 24 : 30;
        var text = Format(Title, (FontFamily)FindResource("UiFont"), fontSize, FontWeights.SemiBold, Colors.White);
        text.MaxTextWidth = Math.Max(1, size.Width - 32);
        text.MaxLineCount = 3;
        text.Trimming = TextTrimming.CharacterEllipsis;
        dc.DrawText(text, new Point(16, size.Height - 16 - text.Height));
    }

    private FormattedText Format(string value, FontFamily family, double size, FontWeight weight, Color color) =>
        new(value, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(family, FontStyles.Normal, weight, FontStretches.Normal), size, new SolidColorBrush(color),
            VisualTreeHelper.GetDpi(this).PixelsPerDip);

    /// <summary>FNV-1a: string.GetHashCode ist pro Prozess zufällig, die Farben sollen aber gleich bleiben.</summary>
    private static int StableHash(string value)
    {
        uint hash = 2166136261;
        foreach (char c in value)
        {
            hash ^= c;
            hash *= 16777619;
        }
        return (int)(hash & 0x7FFFFFFF);
    }

    private static Brush Frozen(Brush brush)
    {
        brush.Freeze();
        return brush;
    }

    private static Color Rgb(int rgb) => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
}
