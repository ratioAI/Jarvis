using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Jarvis.App.Controls;
using Jarvis.App.Services;
using Jarvis.App.Shell;
using Jarvis.Core.Intro;

namespace Jarvis.App.Pages.Home;

/// <summary>
/// Eine Reihe des Startbildschirms: Überschrift, darunter die Kacheln nebeneinander. Die Reihe
/// rollt erst, wenn der Fokus über die vierte sichtbare Kachel hinausgeht, damit links immer etwas Kontext stehen bleibt.
/// </summary>
internal sealed class RowView : StackPanel
{
    public const double TileGap = 24;
    public const int FreeSlots = 3;
    public const double VisibleWidth = MainWindow.StageWidth - 2 * HomePage.SideMargin;
    private const double HeaderFontSize = 26;
    private const double HeaderHeight = 35;
    private const double HeaderGap = 31;
    private const double InactiveTilesOpacity = 0.55;
    /// <summary>Heller als die Kacheln, weil der Titel auch in inaktiven Reihen aus 3 m lesbar bleiben soll.</summary>
    private const double InactiveHeaderOpacity = 0.7;
    private static readonly Duration ScrollDuration = TimeSpan.FromMilliseconds(220);

    private readonly StackPanel _tilesPanel = new() { Orientation = Orientation.Horizontal };
    private readonly TranslateTransform _shift = new();
    private readonly TextBlock _header;

    public RowView(HomeRowModel model, Action<RowView, Tile, HomeTileModel> onFocused)
    {
        Model = model;
        _header = CreateHeader(model.Title);
        Children.Add(_header);
        _tilesPanel.RenderTransform = _shift;
        Children.Add(_tilesPanel);

        foreach (var tileModel in model.Tiles)
        {
            var tile = CreateTile(tileModel);
            tile.Click += (_, _) => tileModel.Activate();
            tile.GotKeyboardFocus += (_, _) => onFocused(this, tile, tileModel);
            Tiles.Add((tile, tileModel));
            // Eigener Platz je Kachel: Sie vergrößert sich beim Fokus selbst, ihr Aufstieg beim Start braucht eine zweite Verschiebung.
            _tilesPanel.Children.Add(new Border { Child = tile, Margin = new Thickness(0, 0, TileGap, 0), RenderTransform = new TranslateTransform() });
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

    /// <summary>Beim Start steigt eine Kachel nach der anderen auf, Reihe für Reihe.</summary>
    public void ShowEntrance(double sinceTakeoff, int row)
    {
        Opacity = HomeEntrance.ComputeRowReveal(sinceTakeoff, row);
        for (int i = 0; i < _tilesPanel.Children.Count; i++)
        {
            double reveal = HomeEntrance.ComputeTileReveal(sinceTakeoff, row, i);
            var slot = _tilesPanel.Children[i];
            slot.Opacity = reveal;
            ((TranslateTransform)slot.RenderTransform).Y = (1 - reveal) * HomeEntrance.TileRise;
        }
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

    private static TextBlock CreateHeader(string title)
    {
        var header = new TextBlock { Text = title, Height = HeaderHeight, Margin = new Thickness(0, 0, 0, HeaderGap) };
        header.SetResourceReference(StyleProperty, "Text.Row");
        header.FontSize = HeaderFontSize;
        return header;
    }

    private static Tile CreateTile(HomeTileModel model) => new()
    {
        Title = model.Title,
        Shape = model.Shape,
        Glyph = model.Glyph ?? "",
        BrandBrush = model.BrandBrush,
        ImagePath = model.ImagePath,
        Badge = model.Badge ?? "",
    };
}
