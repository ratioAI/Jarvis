using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Jarvis.App.Controls;
using Jarvis.App.Services;
using Jarvis.App.Shell;

namespace Jarvis.App.Pages.Home;

/// <summary>
/// Eine Reihe des Startbildschirms: HUD-Überschrift mit Nummer und Linie, darunter die Kacheln nebeneinander. Die Reihe
/// rollt erst, wenn der Fokus über die vierte sichtbare Kachel hinausgeht, damit links immer etwas Kontext stehen bleibt.
/// </summary>
internal sealed class RowView : StackPanel
{
    public const double TileGap = 24;
    public const int FreeSlots = 3;
    public const double VisibleWidth = MainWindow.StageWidth - 2 * HomePage.SideMargin;
    private const double HeaderGap = 18;
    private const string NumberFormat = "00";
    private const string NumberSeparator = "  ";
    private const double RuleGap = 24;
    private const double RuleThickness = 1;
    private const double InactiveTilesOpacity = 0.55;
    /// <summary>Heller als die Kacheln: So hält auch die cyanfarbene Nummer inaktiver Reihen 4,5:1 auf Tinte.</summary>
    private const double InactiveHeaderOpacity = 0.7;
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");
    private static readonly Duration ScrollDuration = TimeSpan.FromMilliseconds(220);

    private readonly StackPanel _tilesPanel = new() { Orientation = Orientation.Horizontal };
    private readonly TranslateTransform _shift = new();
    private readonly Grid _header;

    /// <param name="number">Platz der Reihe von oben, ab 1; steht vor dem Titel.</param>
    public RowView(HomeRowModel model, int number, Action<RowView, Tile, HomeTileModel> onFocused)
    {
        Model = model;
        _header = CreateHeader(number, model.Title);
        Children.Add(_header);
        _tilesPanel.RenderTransform = _shift;
        Children.Add(_tilesPanel);

        foreach (var tileModel in model.Tiles)
        {
            var tile = CreateTile(tileModel);
            tile.Margin = new Thickness(0, 0, TileGap, 0);
            tile.Click += (_, _) => tileModel.Activate();
            tile.GotKeyboardFocus += (_, _) => onFocused(this, tile, tileModel);
            Tiles.Add((tile, tileModel));
            _tilesPanel.Children.Add(tile);
        }
    }

    public HomeRowModel Model { get; }
    public List<(Tile Tile, HomeTileModel Model)> Tiles { get; } = [];

    public double TileHeight => Tiles.Count > 0 ? Tile.SizeOf(Tiles[0].Model.Shape).Height : 0;

    public void SetActive(bool active, bool instant)
    {
        ChangeOpacity(_header, active ? 1 : InactiveHeaderOpacity, instant);
        ChangeOpacity(_tilesPanel, active ? 1 : InactiveTilesOpacity, instant);
    }

    /// <summary>Rollt so, dass die Kachel sichtbar ist; am Ende der Reihe nicht weiter als nötig.</summary>
    public void ScrollTo(int index, bool instant)
    {
        if (Tiles.Count == 0) return;
        double step = Tile.SizeOf(Tiles[0].Model.Shape).Width + TileGap;
        double total = Tiles.Count * step - TileGap;
        double maxScroll = Math.Max(0, total - VisibleWidth);
        double target = -Math.Min(maxScroll, Math.Max(0, (index - FreeSlots) * step));
        if (instant)
        {
            _shift.BeginAnimation(TranslateTransform.XProperty, null);
            _shift.X = target;
            return;
        }
        _shift.BeginAnimation(TranslateTransform.XProperty,
            new DoubleAnimation(target, ScrollDuration) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }

    private static void ChangeOpacity(UIElement element, double opacity, bool isInstant)
    {
        if (isInstant)
        {
            element.BeginAnimation(OpacityProperty, null);
            element.Opacity = opacity;
            return;
        }
        element.BeginAnimation(OpacityProperty, new DoubleAnimation(opacity, ScrollDuration));
    }

    /// <summary>Nummer in Cyan wie alle HUD-Labels, der Titel in Textfarbe, weil er gelesen und nicht nur erkannt werden soll.</summary>
    private static Grid CreateHeader(int number, string title)
    {
        var header = new Grid { Width = VisibleWidth, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, HeaderGap) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var label = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        label.SetResourceReference(StyleProperty, "Text.HudLabel");
        label.Inlines.Add(new Run(number.ToString(NumberFormat, CultureInfo.InvariantCulture)));
        var name = new Run(NumberSeparator + title.ToUpper(German));
        name.SetResourceReference(TextElement.ForegroundProperty, "TextBrush");
        label.Inlines.Add(name);
        header.Children.Add(label);

        var rule = new Rectangle { Height = RuleThickness, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(RuleGap, 0, 0, 0) };
        rule.SetResourceReference(Shape.FillProperty, "HudFrameBrush");
        Grid.SetColumn(rule, 1);
        header.Children.Add(rule);
        return header;
    }

    private static Tile CreateTile(HomeTileModel model) => new()
    {
        Title = model.Title,
        Seed = model.Key,
        Shape = model.Shape,
        Glyph = model.Glyph ?? "",
        BrandBrush = model.BrandBrush,
        ImagePath = model.ImagePath,
        Badge = model.Badge ?? "",
        HasCorners = true,
    };
}
