using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using Jarvis.App.Controls;
using Jarvis.App.Overlay;
using Jarvis.App.Pages;
using Jarvis.App.Services;
using Jarvis.App.Services.Demo;
using Jarvis.App.Shell;
using Jarvis.Core.Input;
using Jarvis.Core.Intro;
using Jarvis.Core.Vpn;

namespace Jarvis.Preview;

/// <summary>Jede Szene bringt die Konsole in einen Zustand, der als Bild gespeichert wird. Module ergänzen ihre Szenen hier.</summary>
internal static class Scenes
{
    private static readonly TimeSpan RunningFor = TimeSpan.FromMinutes(83);
    /// <summary>Die Vorschau hat keine Musik, deshalb zeigt sie die stumme Fassung des Starts.</summary>
    private static readonly IntroScore IntroScore = IntroScore.From(cues: null);

    public static readonly IReadOnlyDictionary<string, Action<PreviewHarness>> All =
        new Dictionary<string, Action<PreviewHarness>>(StringComparer.OrdinalIgnoreCase)
        {
            ["start"] = h => h.Show(),
            ["start-haustier"] = h =>
            {
                h.Show();
                ShowPet(h);
            },
            ["intro-dunkel"] = h => ShowIntro(h, 0),
            ["intro-aufbau"] = h => ShowIntro(h, IntroScore.Buildup[2] + 0.1),
            ["intro-einsatz"] = h => ShowIntro(h, IntroScore.Ignition + 0.12),
            ["intro-lichter"] = h => ShowIntro(h, IntroScore.Beats[7] + 0.2),
            ["intro-lichter-antwort"] = h => ShowIntro(h, IntroScore.Beats[8] + 0.2),
            ["intro-ohne-haustier"] = h => ShowIntro(h, IntroScore.Beats[7] + 0.2, hasPet: false),
            ["intro-ausklang"] = h => ShowIntro(h, IntroScore.Finale + 0.9),
            ["intro-flug"] = h => ShowIntro(h, IntroScore.Takeoff + 1.1),
            ["intro-ankunft"] = h => ShowIntro(h, IntroScore.Landing - 0.1),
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
                // Mit gewählter Musik, damit die Zeile einen Wert zeigt; die Datei muss dafür nicht existieren.
                h.Context.Settings.Intro.MusicPath = Path.Combine(LibraryModule.DemoFolder(h.Context.Paths), "Startmusik.mp3");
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
                // Unter dem Aussehen steht die Auflösung. Eine kleinere vormerken und anwenden: dann läuft die Rückfrage mit Countdown.
                OpenSettings(h, SettingsArea.Display);
                h.Press(UiAction.Down, UiAction.Left, UiAction.Confirm);
            },
            ["einstellungen-koppeln"] = h =>
            {
                // Unter A/B tauschen, Joy-Cons und den zwei Demo-Controllern steht „Neuen Controller koppeln“.
                OpenSettings(h, SettingsArea.Controller);
                h.Press(UiAction.Down, UiAction.Down, UiAction.Down, UiAction.Down, UiAction.Confirm);
            },
        };

    /// <summary>
    /// Der Start, so wie er <paramref name="seconds"/> nach dem Beginn der Musik aussieht.
    /// </summary>
    private static void ShowIntro(PreviewHarness h, double seconds, bool hasPet = true)
    {
        var stage = new IntroStage(h.Window);
        stage.SetLights(RoomLights.LoadImages());
        h.Show();
        var time = TimeSpan.FromSeconds(seconds);
        if (hasPet) ShowPet(h, new Opening(IntroScore, () => time));
        stage.Render(new IntroTimeline(IntroScore).ComputeFrame(time));
        PreviewHarness.Pump();
    }

    /// <summary>Die Vorschau zeichnet einen Platzhalter in ihren eigenen Ordner; echte Bilder liest sie nie.</summary>
    private static void ShowPet(PreviewHarness h, Opening? opening = null)
    {
        if (!Directory.Exists(h.Context.Paths.PetDirectory)) PetPlaceholder.Write(h.Context.Paths.PetDirectory, PetPlaceholder.Still);
        h.Context.Opening = opening;
        PreviewHarness.WaitFor(h.Context.ReloadPet!());
        if (!h.Window.Pet.IsShowing) throw new InvalidOperationException("Der Platzhalter ist nicht zu sehen.");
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
