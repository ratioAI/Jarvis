using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Jarvis.App.Services;
using Jarvis.App.Windows;
using Jarvis.Core.Input;

namespace Jarvis.App.Shell;

/// <summary>Das eine Vollbildfenster der Konsole: Bühne, Seitenstapel, Blätter, Meldungen und Hinweise.</summary>
public partial class MainWindow : Window, INavigator
{
    public const double StageWidth = 1920;
    public const double StageHeight = 1080;
    /// <summary>
    /// Gemeinsame Flucht von Leisten, Startseite und Intro, damit die Ringe des Intros genau im Uhrring der Leiste landen.
    /// MainWindow.xaml setzt denselben Wert für die Leisten und muss bei einer Änderung mitgehen.
    /// </summary>
    public const double StageMargin = 96;
    private static readonly TimeSpan PageTransition = TimeSpan.FromMilliseconds(180);
    private static readonly TimeSpan ToastDuration = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan ToastFade = TimeSpan.FromMilliseconds(250);
    /// <summary>Feste Uhrzeit der Demo; mit Sekunden, damit Vorschaubilder den Sekundenbogen der Uhr zeigen.</summary>
    private static readonly TimeSpan DemoTimeOfDay = new(21, 47, 38);
    private const double DemoCpuPercent = 12;
    private const double DemoMemoryPercent = 41;

    private readonly ConsoleContext _context;
    private readonly Stack<ConsolePage> _pages = new();
    private ConsoleSheet? _sheet;
    private IActionHandler? _hintSource;

    public MainWindow(ConsoleContext context, bool windowed)
    {
        InitializeComponent();
        _context = context;
        context.Navigator = this;
        Finder.Instant = context.ReduceMotion;
        Ambient.Instant = context.ReduceMotion;
        Pet.Instant = context.ReduceMotion;
        Finder.Attach(Stage);

        if (windowed)
        {
            Width = 1280;
            Height = 720;
        }
        else
        {
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowState = WindowState.Maximized;
        }

        PreviewKeyDown += OnPreviewKeyDown;
        context.Pads.PadsChanged += () => { TopBar.ShowPads(context.Pads.Pads); RefreshHints(); };
        context.Vpn.Changed += () => Dispatcher.BeginInvoke(() => TopBar.ShowVpn(context.Vpn.Current));
        TopBar.ShowPads(context.Pads.Pads);
        TopBar.ShowVpn(context.Vpn.Current);
        if (context.IsDemo)
        {
            TopBar.FixedTime = DateTime.Today + DemoTimeOfDay;
            TopBar.FixedLoad = (DemoCpuPercent, DemoMemoryPercent);
        }
    }

    public ConsolePage? CurrentPage => _pages.Count > 0 ? _pages.Peek() : null;
    public ConsoleSheet? CurrentSheet => _sheet;
    public Grid NativeLayer => NativeHost;
    public double StageScale => Math.Min(ActualWidth / StageWidth, ActualHeight / StageHeight);

    public event Action<TimeSpan>? ToastShown;

    public void Navigate(ConsolePage page)
    {
        CurrentPage?.OnHidden();
        _pages.Push(page);
        Present(page, forward: true);
    }

    public bool Back()
    {
        if (_pages.Count <= 1) return false;
        var leaving = _pages.Pop();
        leaving.OnHidden();
        Present(_pages.Peek(), forward: false);
        return true;
    }

    public void GoHome()
    {
        if (_sheet is not null) CloseSheet();
        if (_pages.Count <= 1) return;
        CurrentPage?.OnHidden();
        while (_pages.Count > 1) _pages.Pop();
        Present(_pages.Peek(), forward: false);
    }

    public void ShowSheet(ConsoleSheet sheet)
    {
        if (_sheet is not null) _sheet.OnHidden();
        else CurrentPage?.OnHidden();
        _sheet = sheet;
        SheetHost.Content = sheet;
        SheetLayer.Visibility = Visibility.Visible;
        Animate(sheet, fromOffsetY: 60);
        ShowHintsOf(sheet);
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(sheet.OnShown));
    }

    public void CloseSheet()
    {
        if (_sheet is null) return;
        _sheet.OnHidden();
        _sheet = null;
        SheetHost.Content = null;
        SheetLayer.Visibility = Visibility.Collapsed;
        if (CurrentPage is { } page)
        {
            ShowHintsOf(page);
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(page.OnShown));
        }
    }

    public void ShowToast(string text, string? glyph = null, ToastKind kind = ToastKind.Info)
    {
        // Ein WebView liegt als eigenes Fenster über der Bühne. Oberhalb seiner Fläche ist nur Platz für eine Meldung,
        // jede weitere läge darunter.
        if (IsNativeContentVisible) ToastLayer.Children.Clear();
        var toast = Toast.Create(text, glyph, kind);
        ToastLayer.Children.Add(toast);
        var timer = new DispatcherTimer { Interval = ToastDuration };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            var fade = new DoubleAnimation(0, ToastFade);
            fade.Completed += (_, _) => ToastLayer.Children.Remove(toast);
            toast.BeginAnimation(OpacityProperty, fade);
        };
        timer.Start();
        ToastShown?.Invoke(ToastDuration + ToastFade);
    }

    public void SetAmbient(string? imagePath, string? seed) => Ambient.Show(imagePath, seed);

    /// <summary>
    /// Der Startbildschirm baut sich unter dem Intro schon auf. WPF zeichnet auch unter dessen deckendem Grund jeden Frame
    /// mit, deshalb bleiben Hintergrund und Sucher mit ihren Weichzeichnern verborgen, bis das Intro durchscheint.
    /// </summary>
    public void ShowIntro(UIElement intro)
    {
        IntroLayer.Children.Add(intro);
        IntroLayer.Visibility = Visibility.Visible;
        SetBlurredLayersVisibility(Visibility.Hidden);
    }

    /// <summary>Ab dem Übergang des Intros ist der Startbildschirm zu sehen.</summary>
    public void RevealStageUnderIntro() => SetBlurredLayersVisibility(Visibility.Visible);

    /// <summary>Gibt dem Startbildschirm den Fokus zurück, den ihm das Fenster beim Aktivieren unter dem Intro nehmen kann.</summary>
    public void HideIntro()
    {
        IntroLayer.Children.Clear();
        IntroLayer.Visibility = Visibility.Collapsed;
        RevealStageUnderIntro();
        if (_sheet is null) CurrentPage?.OnShown();
    }

    /// <summary>Verborgen statt eingeklappt, damit das Layout bleibt und der Sucher seinem Ziel weiter folgt.</summary>
    private void SetBlurredLayersVisibility(Visibility visibility)
    {
        Ambient.Visibility = visibility;
        Finder.Visibility = visibility;
    }

    private bool IsNativeContentVisible => NativeHost.Children.OfType<UIElement>().Any(c => c.Visibility == Visibility.Visible);

    public void RefreshHints()
    {
        if (_hintSource is not null) Hints.Show(_hintSource.Hints, _context.Settings.Input.Layout, _context.Pads.PrimaryFamily);
    }

    private void Present(ConsolePage page, bool forward)
    {
        PageHost.Content = page;
        Animate(page, fromOffsetX: forward ? 40 : -40);
        if (_sheet is null) ShowHintsOf(page);
        SetAmbient(page.AmbientImage, null);
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(page.OnShown));
    }

    private void ShowHintsOf(IActionHandler handler)
    {
        if (_hintSource is not null) _hintSource.HintsChanged -= RefreshHints;
        _hintSource = handler;
        handler.HintsChanged += RefreshHints;
        RefreshHints();
    }

    private void Animate(FrameworkElement element, double fromOffsetX = 0, double fromOffsetY = 0)
    {
        if (_context.ReduceMotion) return;
        var shift = new TranslateTransform(fromOffsetX, fromOffsetY);
        element.RenderTransform = shift;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        shift.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, PageTransition) { EasingFunction = ease });
        shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, PageTransition) { EasingFunction = ease });
        element.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, PageTransition));
    }

    /// <summary>Tastatur als Ersatz für den Controller (Entwicklung, Notfall). In Textfeldern bleibt das Tippen frei.</summary>
    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        bool inTextBox = Keyboard.FocusedElement is TextBox;
        UiAction? action = e.Key switch
        {
            Key.Up => UiAction.Up,
            Key.Down => UiAction.Down,
            Key.Left when !inTextBox => UiAction.Left,
            Key.Right when !inTextBox => UiAction.Right,
            Key.Enter => UiAction.Confirm,
            Key.Space when !inTextBox => UiAction.Confirm,
            Key.Escape => UiAction.Back,
            Key.Back when !inTextBox => UiAction.Back,
            Key.BrowserBack => UiAction.Back,
            Key.F1 => UiAction.Info,
            Key.F2 or Key.Apps => UiAction.Options,
            Key.F3 => UiAction.Search,
            Key.F10 => UiAction.Menu,
            Key.F11 or Key.BrowserHome => UiAction.Home,
            Key.PageUp => UiAction.PageLeft,
            Key.PageDown => UiAction.PageRight,
            _ => null,
        };
        if (action is null) return;
        e.Handled = true;
        // Eigene Tasten bleiben geschluckt und lösen nichts aus; durchgelassen nähme ein fokussierter Knopf Enter als Klick.
        if (InputSender.IsOwnInput()) return;
        _context.Input.Dispatch(action.Value);
    }
}
