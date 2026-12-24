using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using Jarvis.App.Controls;
using Jarvis.App.Overlay;
using Jarvis.App.Pages;
using Jarvis.App.Services;
using Jarvis.App.Services.Demo;
using Jarvis.Core.Input;
using Jarvis.Core.Intro;
using Jarvis.Core.Vpn;

namespace Jarvis.Preview;

/// <summary>Jede Szene bringt die Konsole in einen Zustand, der als Bild gespeichert wird. Module ergänzen ihre Szenen hier.</summary>
internal static class Scenes
{
    private static readonly TimeSpan RunningFor = TimeSpan.FromMinutes(83);
    /// <summary>Vier Schläge Einzähler und dann der Einsatz, wie bei vielen Rocksongs; die Vorschau hat keine Musik.</summary>
    private static readonly MusicCues IntroCues = new(
        [TimeSpan.FromMilliseconds(500), TimeSpan.FromMilliseconds(1000), TimeSpan.FromMilliseconds(1500), TimeSpan.FromMilliseconds(2000)],
        TimeSpan.FromMilliseconds(2500));
    /// <summary>Fester Abend, damit Begrüßung und Datum auf jedem Vorschaubild gleich sind.</summary>
    private static readonly DateTime IntroEvening = new(2026, 12, 17, 21, 47, 0);

    public static readonly IReadOnlyDictionary<string, Action<PreviewHarness>> All =
        new Dictionary<string, Action<PreviewHarness>>(StringComparer.OrdinalIgnoreCase)
        {
            ["start"] = h => h.Show(),
            ["start-haustier"] = h =>
            {
                // Die Vorschau zeichnet einen Platzhalter in ihren eigenen Ordner; echte Bilder liest sie nie.
                PetPlaceholder.Write(h.Context.Paths.PetDirectory, PetPlaceholder.Still);
                h.Show();
                PreviewHarness.WaitFor(h.Context.ReloadPet!());
                if (!h.Window.Pet.IsShowing) throw new InvalidOperationException("Der Platzhalter ist nicht zu sehen.");
            },
            ["intro-einzaehler"] = h => ShowIntro(h, TimeSpan.FromMilliseconds(2200)),
            ["intro-zuendung"] = h => ShowIntro(h, TimeSpan.FromMilliseconds(2800)),
            ["intro-systeme"] = h => ShowIntro(h, TimeSpan.FromMilliseconds(4600)),
            ["intro-name"] = h => ShowIntro(h, TimeSpan.FromMilliseconds(7300)),
            ["intro-uebergang"] = h => ShowIntro(h, TimeSpan.FromMilliseconds(8400)),
            ["start-reihe"] = h =>
            {
                h.Show();
                h.Press(UiAction.Down, UiAction.Right, UiAction.Right, UiAction.Right, UiAction.Right, UiAction.Right);
            },
            ["start-streaming"] = h =>
            {
                h.Show();
                // Darüber liegen Weiterspielen, Alle Spiele und Party.
                h.Press(UiAction.Down, UiAction.Down, UiAction.Down, UiAction.Right);
            },
            ["streaming-optionen"] = h =>
            {
                h.Show();
                h.Press(UiAction.Down, UiAction.Down, UiAction.Down, UiAction.Options);
            },
            ["start-web"] = h =>
            {
                h.Show();
                h.Press(UiAction.Down, UiAction.Down, UiAction.Down, UiAction.Down, UiAction.Right);
            },
            ["start-system"] = h =>
            {
                h.Show();
                h.Press(UiAction.Down, UiAction.Down, UiAction.Down, UiAction.Down, UiAction.Down);
            },
            ["tastatur"] = h =>
            {
                h.Show();
                h.Context.PromptText!(new TextPromptRequest("Suchen", "wetter berl", IsPassword: false, Done: _ => { }));
                h.Press(UiAction.Right, UiAction.Right, UiAction.Right, UiAction.Right, UiAction.Right, UiAction.Right, UiAction.Right);
                h.Press(UiAction.Confirm);
            },
            ["tastatur-symbole"] = h =>
            {
                h.Show();
                h.Context.PromptText!(new TextPromptRequest("WLAN-Passwort", "Sommer2026", IsPassword: true, Done: _ => { }));
                h.Press(UiAction.Info, UiAction.Right, UiAction.Right);
            },
            ["handy-kopplung"] = h =>
            {
                h.Show();
                h.Context.ShowPhonePairing!();
            },
            ["browser-start"] = h =>
            {
                h.Show();
                h.Context.Browser.Open();
            },
            ["browser-seite"] = h =>
            {
                h.Show();
                h.Context.Browser.Open("https://de.wikipedia.org/wiki/Spielkonsole");
            },
            ["browser-sperre"] = h =>
            {
                h.Show();
                h.Context.Browser.Open();
                ((DemoVpn)h.Context.Vpn).Simulate(new VpnSnapshot(VpnState.Down, "DE"));
            },
            ["browser-tabs"] = h =>
            {
                h.Show();
                h.Context.Browser.Open("https://ipleak.net");
                h.Context.Browser.Open("https://de.wikipedia.org");
                h.Context.Browser.Open("https://www.youtube.com/tv", BrowserMode.Tv);
                h.Press(UiAction.Menu);
            },
            ["bibliothek"] = h =>
            {
                h.Show();
                OpenLibrary(h);
                h.Press(UiAction.Right, UiAction.Right);
            },
            ["bibliothek-leer"] = h =>
            {
                h.Context.Library = DemoLibrary.CreateEmpty();
                h.Show();
                OpenLibrary(h);
            },
            ["spiel-optionen"] = h =>
            {
                h.Show();
                h.Press(UiAction.Options);
            },
            ["dateiauswahl"] = h =>
            {
                CreateDemoFiles(LibraryModule.DemoFolder(h.Context.Paths));
                h.Show();
                h.Context.ShowAddGame!();
                PreviewHarness.WaitFor(((FilePickerPage)h.Context.Navigator.CurrentPage!).Listing);
            },
            ["overlay"] = h => OpenOverlayOverGame(h),
            ["overlay-beenden"] = h =>
            {
                OpenOverlayOverGame(h);
                h.Press(UiAction.Down, UiAction.Confirm);
            },
            ["overlay-ein-aus"] = h =>
            {
                OpenOverlayOverGame(h);
                h.Press(UiAction.Menu);
            },
            ["ein-aus"] = h =>
            {
                h.Show();
                h.Context.ShowPowerMenu();
                PreviewHarness.Pump();
            },
            ["einstellungen-ton"] = h => OpenSettings(h, SettingsArea.Sound),
            ["einstellungen-intro"] = h =>
            {
                // Mit gewählter Musik und Namen, damit die Zeilen des Intros Werte zeigen; die Datei muss dafür nicht existieren.
                var intro = h.Context.Settings.Intro;
                intro.MusicPath = Path.Combine(LibraryModule.DemoFolder(h.Context.Paths), "Startmusik.mp3");
                intro.GreetingName = "Alexander";
                OpenSettings(h, SettingsArea.Sound);
            },
            ["einstellungen-bild"] = h => OpenSettings(h, SettingsArea.Display),
            ["einstellungen-controller"] = h => OpenSettings(h, SettingsArea.Controller),
            ["einstellungen-netzwerk"] = h => OpenSettings(h, SettingsArea.Network),
            ["einstellungen-vpn"] = h => OpenSettings(h, SettingsArea.Vpn),
            ["einstellungen-bibliothek"] = h => OpenSettings(h, SettingsArea.Library),
            ["einstellungen-system"] = h => OpenSettings(h, SettingsArea.System),
            ["einstellungen-haustier"] = h =>
            {
                // Der Schalter erscheint nur, wenn der Ordner des Haustiers existiert.
                PetPlaceholder.Write(h.Context.Paths.PetDirectory, PetPlaceholder.Still);
                OpenSettings(h, SettingsArea.System);
            },
            ["einstellungen-info"] = h =>
            {
                // Lippensynchron hat einen Infotext; − zeigt ihn als Blatt.
                OpenSettings(h, SettingsArea.Sound);
                h.Press(UiAction.Down, UiAction.Down, UiAction.Info);
            },
            ["einstellungen-behalten"] = h =>
            {
                // Kleinere Auflösung vormerken und anwenden: dann läuft die Rückfrage mit Countdown.
                OpenSettings(h, SettingsArea.Display);
                h.Press(UiAction.Left, UiAction.Confirm);
            },
            ["einstellungen-koppeln"] = h =>
            {
                // Unter A/B tauschen, Joy-Cons und den zwei Demo-Controllern steht „Neuen Controller koppeln“.
                OpenSettings(h, SettingsArea.Controller);
                h.Press(UiAction.Down, UiAction.Down, UiAction.Down, UiAction.Down, UiAction.Confirm);
            },
        };

    /// <summary>
    /// Das Intro über dem Startbildschirm, so wie es <paramref name="at"/> nach dem Start der Musik aussieht. Die
    /// Systemzeilen kommen aus den Demo-Diensten, damit das Bild zeigt, was die Konsole wirklich meldet.
    /// </summary>
    private static void ShowIntro(PreviewHarness h, TimeSpan at)
    {
        h.Show();
        var context = h.Context;
        var intro = new IntroView(isMotionReduced: false);
        intro.SetStatus(IntroStatus.DescribeLines(context.Pads.Pads.Count, context.Library.Games.Count, context.Vpn.Current, isNetworkUp: true,
            context.Updates.CurrentVersion.ToString()));
        string date = IntroEvening.ToString("dddd, d. MMMM yyyy", CultureInfo.GetCultureInfo("de-DE"));
        intro.SetGreeting(Greeting.Compose(IntroEvening, "Alexander"), date);
        intro.Render(new IntroTimeline(IntroCues, isMotionReduced: false).ComputeFrame(at));
        h.Window.Stage.Children.Add(intro);
        PreviewHarness.Pump();
    }

    private static void OpenLibrary(PreviewHarness h)
    {
        h.Context.Navigator.Navigate(h.Context.CreateLibraryPage!());
        PreviewHarness.Pump();
    }

    /// <summary>Ein paar erfundene Ordner und Dateien; die Textdatei zeigt, dass nur passende Endungen erscheinen.</summary>
    private static void CreateDemoFiles(string folder)
    {
        foreach (var name in new[] { "Emulatoren", "Indie-Spiele", "Werkzeuge" })
            Directory.CreateDirectory(Path.Combine(folder, name));
        foreach (var name in new[] { "Nebelküste.exe", "Orbit Drift.lnk", "Kartenhaus.exe", "liesmich.txt" })
            File.WriteAllText(Path.Combine(folder, name), "");
    }

    /// <summary>Reihenfolge der Bereiche in der linken Spalte der Einstellungen.</summary>
    private enum SettingsArea
    {
        Sound,
        Display,
        Controller,
        Network,
        Vpn,
        Library,
        System,
    }

    /// <summary>Einstellungen über dem Startbildschirm, Bereich gewählt und Fokus auf seiner ersten Zeile.</summary>
    private static void OpenSettings(PreviewHarness h, SettingsArea area)
    {
        h.Show();
        h.Context.Navigator.Navigate(h.Context.CreateSettingsPage());
        PreviewHarness.Pump();
        for (int i = 0; i < (int)area; i++) h.Press(UiAction.Down);
        h.Press(UiAction.Right);
    }

    /// <summary>Overlay über dem Demo-Spiel „Nebelküste“, das seit 1:23 h läuft.</summary>
    private static void OpenOverlayOverGame(PreviewHarness h)
    {
        h.Show();
        var game = h.Context.Library.Games.First(g => g.Title == "Nebelküste");
        ((DemoLauncher)h.Context.Launcher).Simulate(game, DateTimeOffset.Now - RunningFor);
        h.Press(UiAction.Home);
        h.TopWindow = Application.Current.Windows.OfType<OverlayWindow>().Single();
    }
}
