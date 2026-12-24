using System.Windows;
using System.Windows.Controls;

namespace Jarvis.App.Controls;

/// <summary>
/// Tastensymbol für Hinweise: Buchstaben im gefüllten Kreis, Schultertasten als Pille.
/// Eigene Zeichnung statt Herstellergrafiken.
/// </summary>
public sealed class ButtonGlyph : Border
{
    public const double Size = 34;

    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(
        nameof(Label), typeof(string), typeof(ButtonGlyph), new PropertyMetadata("", (d, _) => ((ButtonGlyph)d).Rebuild()));

    private readonly TextBlock _text = new()
    {
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
        FontWeight = FontWeights.SemiBold,
    };

    public ButtonGlyph()
    {
        Height = Size;
        MinWidth = Size;
        Child = _text;
        _text.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");
        _text.SetResourceReference(TextBlock.ForegroundProperty, "OnAccentBrush");
        SetResourceReference(BackgroundProperty, "AccentBrush");
        Rebuild();
    }

    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    private void Rebuild()
    {
        var label = Label ?? "";
        _text.Text = label;
        bool round = label.Length == 1;
        CornerRadius = new CornerRadius(Size / 2);
        Padding = round ? new Thickness(0) : new Thickness(10, 0, 10, 0);
        Width = round ? Size : double.NaN;
        _text.FontSize = round ? 18 : 15;
    }
}
