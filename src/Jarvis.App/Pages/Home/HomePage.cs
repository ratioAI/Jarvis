using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Jarvis.App.Controls;
using Jarvis.App.Services;
using Jarvis.App.Shell;
using Jarvis.Core.Input;
using Jarvis.Core.Intro;

namespace Jarvis.App.Pages.Home;

/// <summary>
/// Startbildschirm: vor dem Zimmer Titel und Metadaten der gewählten Kachel, darunter die Reihen. Die aktive Reihe rastet
/// immer auf derselben Höhe ein; X öffnet Optionen, Y die Suche, + das Ein/Aus-Menü, ZR streichelt das Haustier.
/// </summary>
public sealed class HomePage : ConsolePage
{
    public const double SideMargin = MainWindow.StageMargin;
    public const double HeroTop = 182;
    /// <summary>Bis hierhin reicht der Titel; rechts davon sitzt das Haustier.</summary>
    private const double HeroWidth = 1060;
    /// <summary>Lange Titel stehen kleiner auf zwei Zeilen, statt nach der halben Länge abzubrechen.</summary>
    private const double LongTitleFontSize = 60;
    private const double LongTitleLineHeight = 70;
    private const double MetaGap = 5;
    private const double MetaFontSize = 26;
    /// <summary>Oberkante der aktiven Reihe; darüber bleibt Platz für die Vergrößerung der fokussierten Kachel.</summary>
    public const double RowsTop = 552;
    public const double RowsBottom = 996;
    public const double RowGap = 28;
    /// <summary>Darüber verschwinden hochgerollte Reihen, damit sie nicht über die Pfoten des Haustiers laufen.</summary>
    private const double ScaleRoom = RowsTop - RoomBackdrop.PawLineY;
    private static readonly Duration ScrollDuration = TimeSpan.FromMilliseconds(240);

    private readonly TextBlock _heroTitle = new() { MaxWidth = HeroWidth, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly TextBlock _heroMeta = new() { MaxWidth = HeroWidth, HorizontalAlignment = HorizontalAlignment.Left };
    /// <summary>Misst die Breite eines Titels in voller Größe, ohne den gezeigten anzufassen.</summary>
    private readonly TextBlock _titleProbe = new();
    private readonly StackPanel _hero = new();
    private readonly StackPanel _rowsPanel = new();
    private readonly TranslateTransform _rowsShift = new();
    private readonly List<RowView> _rows = [];
    private HomeTileModel? _focusedModel;
    private string? _focusedRowKey;
    private int _focusedIndex;
    private RowView? _activeRow;
    private bool _rebuildPending;

    public HomePage(ConsoleContext context) : base(context)
    {
        var root = new Canvas();
        _heroTitle.SetResourceReference(StyleProperty, "Text.Hero");
        _titleProbe.SetResourceReference(StyleProperty, "Text.Hero");
        _heroMeta.SetResourceReference(StyleProperty, "Text.Body");
        _heroMeta.SetResourceReference(TextBlock.ForegroundProperty, "TextDimBrush");
        _hero.Children.Add(_heroTitle);
        _heroMeta.FontSize = MetaFontSize;
        _heroMeta.Margin = new Thickness(4, MetaGap, 0, 0);
        _hero.Children.Add(_heroMeta);
        root.Place(_hero, SideMargin, HeroTop);

        var viewport = new Canvas { Width = 1920, Height = RowsBottom - RowsTop + ScaleRoom, ClipToBounds = true };
        Canvas.SetTop(viewport, RowsTop - ScaleRoom);
        _rowsPanel.RenderTransform = _rowsShift;
        _rowsPanel.Margin = new Thickness(SideMargin, ScaleRoom, 0, 0);
        viewport.Children.Add(_rowsPanel);
        root.Children.Add(viewport);
        Content = root;

        foreach (var source in context.HomeRows) source.Changed += ScheduleRebuild;
        context.StrokePetChanged += RaiseHintsChanged;
        Rebuild();
    }

    public override bool ShowsRoom => true;

    public override IReadOnlyList<Hint> Hints
    {
        get
        {
            var hints = new List<Hint> { new(UiAction.Confirm, _focusedModel?.ActionText ?? "Öffnen") };
            if (_focusedModel?.ShowOptions is not null) hints.Add(new Hint(UiAction.Options, "Optionen"));
            hints.Add(new Hint(UiAction.Search, "Suchen"));
            if (Context.StrokePet is not null) hints.Add(new Hint(UiAction.TriggerRight, "Streicheln"));
            hints.Add(new Hint(UiAction.Menu, "Ein/Aus"));
            return hints;
        }
    }

    public override bool HandleAction(UiAction action)
    {
        switch (action)
        {
            case UiAction.Options when _focusedModel?.ShowOptions is { } showOptions:
                showOptions();
                return true;
            case UiAction.Search:
                Context.Browser.Open();
                return true;
            case UiAction.Menu:
                Context.ShowPowerMenu();
                return true;
            case UiAction.TriggerRight when Context.StrokePet is { } stroke:
                stroke();
                // Kein Tastenklang: Das Haustier antwortet mit seinem Schnurren.
                return false;
            case UiAction.PageLeft or UiAction.PageRight:
                return JumpWithinRow(action == UiAction.PageRight);
            case UiAction.Back:
                return FocusFirstTileOfActiveRow();
            default:
                return base.HandleAction(action);
        }
    }

    /// <summary>Baut die Seite nach dem Start Schlag für Schlag auf.</summary>
    public void ShowEntrance(double sinceTakeoff)
    {
        _hero.Opacity = HomeEntrance.ComputeReveal(sinceTakeoff, HomeEntrance.TitleBeat);
        for (int i = 0; i < _rows.Count; i++) _rows[i].ShowEntrance(sinceTakeoff, i);
    }

    protected override FrameworkElement? DefaultFocus() => LastFocusedTile() ?? _rows.FirstOrDefault()?.Tiles.FirstOrDefault().Tile;

    /// <summary>Die zuletzt gewählte Kachel nach einem Neuaufbau; ist sie weg (ausgeblendet), die an ihrer Stelle in der Reihe.</summary>
    private Tile? LastFocusedTile()
    {
        if (_focusedModel is null) return null;
        var same = _rows.SelectMany(r => r.Tiles).FirstOrDefault(t => t.Model.Key == _focusedModel.Key).Tile;
        if (same is not null) return same;
        var row = _rows.FirstOrDefault(r => r.Model.Key == _focusedRowKey);
        return row is null ? null : row.Tiles[Math.Min(_focusedIndex, row.Tiles.Count - 1)].Tile;
    }

    private void ScheduleRebuild()
    {
        if (_rebuildPending) return;
        _rebuildPending = true;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            _rebuildPending = false;
            Rebuild();
        }));
    }

    private void Rebuild()
    {
        _rows.Clear();
        _rowsPanel.Children.Clear();
        foreach (var source in Context.HomeRows.OrderBy(s => s.Order))
        {
            foreach (var model in source.Build().Where(r => r.Tiles.Count > 0))
            {
                var row = new RowView(model, OnTileFocused) { Margin = new Thickness(0, 0, 0, RowGap) };
                row.SetActive(false, instant: true);
                _rows.Add(row);
                _rowsPanel.Children.Add(row);
            }
        }
        // Ein offenes Blatt (z. B. Optionen nach „Favorit“) behält den Fokus; OnShown holt die Kachel zurück, sobald es zu ist.
        if (_focusedModel is null || !IsLoaded || !IsInFront) return;
        Dispatcher.BeginInvoke(new Action(() => DefaultFocus()?.Focus()), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void OnTileFocused(RowView row, Tile tile, HomeTileModel model)
    {
        bool hintsChange = _focusedModel?.ShowOptions is null != model.ShowOptions is null || _focusedModel?.ActionText != model.ActionText;
        int index = row.Tiles.FindIndex(t => t.Tile == tile);
        _focusedModel = model;
        _focusedRowKey = row.Model.Key;
        _focusedIndex = index;
        ShowTitle(model.Title);
        _heroMeta.Text = model.Meta ?? "";

        bool instant = Context.ReduceMotion;
        if (_activeRow != row)
        {
            _activeRow?.SetActive(false, instant);
            row.SetActive(true, instant);
            _activeRow = row;
            ScrollRowsTo(row, instant);
        }
        row.ScrollTo(index, instant);
        if (hintsChange) RaiseHintsChanged();
    }

    private void ShowTitle(string title)
    {
        _titleProbe.Text = title;
        _titleProbe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        bool isLong = _titleProbe.DesiredSize.Width > HeroWidth;
        _heroTitle.Text = title;
        _heroTitle.TextWrapping = isLong ? TextWrapping.Wrap : TextWrapping.NoWrap;
        if (isLong)
        {
            _heroTitle.FontSize = LongTitleFontSize;
            _heroTitle.LineHeight = LongTitleLineHeight;
            _heroTitle.MaxHeight = 2 * LongTitleLineHeight;
            return;
        }
        _heroTitle.ClearValue(TextBlock.FontSizeProperty);
        _heroTitle.ClearValue(TextBlock.LineHeightProperty);
        _heroTitle.ClearValue(MaxHeightProperty);
    }

    private void ScrollRowsTo(RowView row, bool instant)
    {
        double offset = 0;
        foreach (var r in _rows)
        {
            if (r == row) break;
            offset += r.ActualHeight + RowGap;
        }
        if (instant)
        {
            _rowsShift.BeginAnimation(TranslateTransform.YProperty, null);
            _rowsShift.Y = -offset;
            return;
        }
        _rowsShift.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(-offset, ScrollDuration) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }

    /// <summary>L/R springt eine Bildschirmbreite weiter, für lange Bibliotheksreihen.</summary>
    private bool JumpWithinRow(bool forward)
    {
        if (_activeRow is null || Keyboard.FocusedElement is not Tile current) return false;
        int index = _activeRow.Tiles.FindIndex(t => t.Tile == current);
        if (index < 0) return false;
        int target = Math.Clamp(index + (forward ? 6 : -6), 0, _activeRow.Tiles.Count - 1);
        return target != index && _activeRow.Tiles[target].Tile.Focus();
    }

    /// <summary>B auf dem Startbildschirm springt an den Anfang der Reihe, wie man es von Konsolen kennt.</summary>
    private bool FocusFirstTileOfActiveRow()
    {
        if (_activeRow is null || _activeRow.Tiles.Count == 0) return false;
        var first = _activeRow.Tiles[0].Tile;
        return !first.IsKeyboardFocused && first.Focus();
    }
}
