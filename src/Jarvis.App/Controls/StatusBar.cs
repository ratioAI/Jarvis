using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using Jarvis.App.Theme;
using Jarvis.App.Windows;
using Jarvis.Core.Diagnostics;
using Jarvis.Core.Input;
using Jarvis.Core.Vpn;

namespace Jarvis.App.Controls;

/// <summary>
/// Obere Leiste, rechtsbündig: Controller mit Akku, VPN-Zustand mit Flagge, Systemlast, Datum, Uhrzeit und ganz außen
/// der Uhrring.
/// </summary>
public sealed class StatusBar : Grid
{
    private const double BarHeight = 48;
    private const double TimeFontSize = 30;
    private const double ItemGap = 28;
    private const double RingGap = 16;
    private const string TimeFormat = "HH:mm";
    private const string DateFormat = "ddd d. MMM";
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");
    /// <summary>
    /// Kürzer als eine Sekunde, weil der DispatcherTimer mit jedem Tick etwas nachgeht und bei genau einer Sekunde ab und
    /// zu eine Sekunde überspringt. Der Uhrring zeichnet trotzdem nur beim Sekundenwechsel neu.
    /// </summary>
    private static readonly TimeSpan ClockInterval = TimeSpan.FromMilliseconds(250);
    /// <summary>Seltener als die Uhr: Die Last schwankt ständig, und eine zappelnde Zahl liest sich aus drei Metern schlecht.</summary>
    private static readonly TimeSpan LoadInterval = TimeSpan.FromSeconds(2);
    /// <summary>Mit diesem Wert ist die Anzeige der Last am breitesten; so viel Platz hält die Leiste ihr frei.</summary>
    private const double MaxLoadPercent = 100;

    private readonly PadChips _pads = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly Border _vpnChip;
    private readonly TextBlock _vpnShield;
    private readonly Image _vpnFlag = new() { Width = 28, Height = 21, Margin = new Thickness(10, 0, 0, 0), Stretch = Stretch.Uniform };
    private readonly TextBlock _vpnText = Label("", "Text.Label");
    private readonly TextBlock _load = QuietLabel();
    private readonly TextBlock _time = Label("", "Text.Row");
    private readonly TextBlock _date = QuietLabel();
    private readonly ClockRing _ring = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly SystemLoadReader _loadReader = new();
    private readonly DispatcherTimer _clockTimer = new() { Interval = ClockInterval };
    private readonly DispatcherTimer _loadTimer = new() { Interval = LoadInterval };

    public StatusBar()
    {
        Height = BarHeight;

        _vpnShield = Icon(Icons.Shield, 22);
        var vpnContent = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        vpnContent.Children.Add(_vpnShield);
        vpnContent.Children.Add(_vpnFlag);
        _vpnText.Margin = new Thickness(10, 0, 0, 0);
        vpnContent.Children.Add(_vpnText);
        _vpnChip = new Border { Child = vpnContent };
        _vpnChip.SetResourceReference(StyleProperty, "Chip");

        _load.Margin = new Thickness(ItemGap, 0, 0, 0);
        Typography.SetNumeralAlignment(_load, FontNumeralAlignment.Tabular);
        // Feste Breite, sonst rückten VPN und Controller bei jedem Sprung von 9 auf 10 % zur Seite.
        _load.Width = MeasureWidestLoad();
        _load.TextAlignment = TextAlignment.Right;
        _time.Margin = new Thickness(ItemGap, 0, 0, 0);
        _time.FontSize = TimeFontSize;
        Typography.SetNumeralAlignment(_time, FontNumeralAlignment.Tabular);
        _date.Margin = new Thickness(ItemGap, 0, 0, 0);
        _ring.Margin = new Thickness(RingGap, 0, 0, 0);

        var right = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        right.Children.Add(_pads);
        right.Children.Add(_vpnChip);
        right.Children.Add(_load);
        right.Children.Add(_date);
        right.Children.Add(_time);
        right.Children.Add(_ring);
        Children.Add(right);

        _clockTimer.Tick += (_, _) => UpdateClock();
        _loadTimer.Tick += (_, _) => UpdateLoad();
        Loaded += (_, _) => StartUpdates();
        Unloaded += (_, _) => StopUpdates();
    }

    /// <summary>Feste Uhrzeit für Vorschaubilder.</summary>
    public DateTime? FixedTime { get; set; }

    /// <summary>Feste Auslastung in Prozent für Vorschaubilder; die echte Last wäre auf jedem Bild eine andere.</summary>
    public (double Cpu, double Memory)? FixedLoad { get; set; }

    public void ShowPads(IReadOnlyList<PadInfo> pads) => _pads.Show(pads);

    public void ShowVpn(VpnSnapshot snapshot)
    {
        _vpnShield.SetResourceReference(TextBlock.ForegroundProperty, VpnLook.ShieldBrushKey(snapshot.State));
        _vpnFlag.Source = FlagImages.For(snapshot.Country);
        _vpnFlag.Visibility = _vpnFlag.Source is null ? Visibility.Collapsed : Visibility.Visible;
        _vpnText.Text = snapshot.State switch
        {
            VpnState.Unavailable => "Kein VPN",
            VpnState.Disabled => "VPN gesperrt",
            _ => snapshot.Country.ToUpperInvariant(),
        };
    }

    private void StartUpdates()
    {
        UpdateClock();
        UpdateLoad();
        _clockTimer.Start();
        if (FixedLoad is null) _loadTimer.Start();
    }

    private void StopUpdates()
    {
        _clockTimer.Stop();
        _loadTimer.Stop();
    }

    private void UpdateClock()
    {
        var now = FixedTime ?? DateTime.Now;
        _time.Text = now.ToString(TimeFormat, German);
        _date.Text = now.ToString(DateFormat, German);
        _ring.Show(now);
    }

    private void UpdateLoad()
    {
        if (FixedLoad is { } fixedLoad)
        {
            _load.Text = SystemLoad.Describe(fixedLoad.Cpu, fixedLoad.Memory);
            return;
        }
        if (_loadReader.TryRead(out double cpu, out double memory)) _load.Text = SystemLoad.Describe(cpu, memory);
    }

    /// <summary>Aufgerundet, weil die Bühne Layout-Rundung nutzt und ein halbes Pixel zu wenig das letzte Zeichen abschnitte.</summary>
    private static double MeasureWidestLoad()
    {
        var probe = new TextBlock
        {
            Text = SystemLoad.Describe(MaxLoadPercent, MaxLoadPercent),
            Style = (Style)Application.Current.FindResource("Text.Bar"),
        };
        Typography.SetNumeralAlignment(probe, FontNumeralAlignment.Tabular);
        probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return Math.Ceiling(probe.DesiredSize.Width);
    }

    private static TextBlock Icon(string glyph, double size)
    {
        var icon = new TextBlock { Text = glyph, FontSize = size };
        icon.SetResourceReference(StyleProperty, "Text.Icon");
        icon.FontSize = size;
        return icon;
    }

    private static TextBlock Label(string text, string style)
    {
        var label = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center };
        label.SetResourceReference(StyleProperty, style);
        return label;
    }

    /// <summary>Last und Datum stehen leiser neben der Uhrzeit, die man aus drei Metern zuerst sucht.</summary>
    private static TextBlock QuietLabel()
    {
        var label = Label("", "Text.Bar");
        label.SetResourceReference(TextBlock.ForegroundProperty, "TextDimBrush");
        return label;
    }
}
