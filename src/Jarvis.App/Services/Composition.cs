using System;
using System.Windows;
using Jarvis.App.Overlay;
using Jarvis.App.Pages;
using Jarvis.App.Pages.Home;
using Jarvis.App.Pet;
using Jarvis.App.Services.Demo;
using Jarvis.App.Shell;
using Jarvis.App.Theme;
using Jarvis.App.Windows;
using Jarvis.Core.Diagnostics;
using Jarvis.Core.Settings;

namespace Jarvis.App.Services;

/// <summary>
/// Setzt die Konsole zusammen: hier wählt jedes Modul seinen echten Dienst oder, mit „--demo“ und in der
/// Vorschau, den Demo-Dienst. Seiten kennen nur die Schnittstellen im <see cref="ConsoleContext"/>.
/// </summary>
public static class Composition
{
    public static ConsoleContext Create(AppPaths paths, ConsoleSettings settings, JsonFileStore<ConsoleSettings> store,
        FileLog log, IPadHub pads, bool demo, bool reduceMotion = false, bool isRestart = false)
    {
        var secretsStore = new JsonFileStore<ConsoleSecrets>(paths.SecretsFile);
        var context = new ConsoleContext
        {
            Paths = paths,
            Settings = settings,
            SettingsStore = store,
            Log = log,
            Secrets = secretsStore.Load(),
            SecretsStore = secretsStore,
            Pads = pads,
            Sounds = new SoundBoard { Enabled = settings.Input.UiSounds && !reduceMotion },
            Library = new DemoLibrary(DateTimeOffset.Now),
            Vpn = new DemoVpn(),
            Launcher = new DemoLauncher(),
            Browser = new DemoBrowser(),
            Keyboard = new DemoKeyboard(),
            Volume = new DemoVolume(),
            Updates = new DemoUpdates(),
            IsDemo = demo,
            IsRestart = isRestart,
            ReduceMotion = reduceMotion,
        };
        var settingsServices = demo ? DemoSettingsServices.Create() : CreateSettingsServices(log);
        context.CreateSettingsPage = () => new SettingsPage(context, settingsServices);
        LibraryModule.Register(context, demo);
        // Vor dem Fenster, weil die obere Leiste sich beim Erstellen an context.Vpn hängt.
        if (!demo) context.Vpn = BridgeConnection.Start(context);
        return context;
    }

    /// <summary>Echte Geräte für die Einstellungen; angefasst werden sie erst, wenn die Seite sie braucht.</summary>
    private static SettingsServices CreateSettingsServices(FileLog log) =>
        new(new AudioDevices(log), new EqualizerApo(log), new DisplayModes(log), new BluetoothPairing(log), new WifiNetworks(log));

    /// <summary>Verbindet Fenster, Eingabe und Startbildschirm, nachdem das Fenster existiert.</summary>
    public static void Attach(ConsoleContext context, MainWindow window)
    {
        context.Input = new InputRouter(context, window);
        LibraryModule.Attach(context, window);
        AttachHomeMusic(context, window);
        AttachSystem(context, window);
        AttachUpdates(context, window);
        context.HomeRows.Add(new LibraryRowSource(context));
        context.HomeRows.Add(new WebRowSource(context));
        context.HomeRows.Add(new SystemRowSource(context));
        AttachStreaming(context, window);
        AttachKeyboard(context);
        AttachPhoneKeyboard(context, window);
        // Auch in der Demo: die Seite legt dort kein WebView an und bewegt keinen Zeiger.
        context.Browser = new BrowserService(context);
        window.Navigate(new HomePage(context));
        AttachPet(context, window);
    }

    /// <summary>Das Haustier auf dem Startbildschirm; ohne den Ordner „pet“ bleibt es bei einer Zeile im Protokoll.</summary>
    private static void AttachPet(ConsoleContext context, MainWindow window)
    {
        var player = new PetPlayer(context, window);
        context.ReloadPet = player.ReloadAsync;
        context.PetLoading = player.ReloadAsync();
        context.LoadPetOpening = player.LoadOpeningAsync;
    }

    /// <summary>
    /// Ein Spiel bringt eigenen Ton mit; die Startmusik weicht, sobald es läuft, nicht schon beim Druck auf A. In der Demo
    /// startet keins wirklich.
    /// </summary>
    private static void AttachHomeMusic(ConsoleContext context, MainWindow window)
    {
        context.HomeMusic = new HomeMusic(context, window);
        context.FadeOutStartMusic = context.HomeMusic.MakeRoom;
        context.Launcher.RunningGameChanged += () =>
        {
            if (!context.IsDemo && context.Launcher.RunningGame is not null) context.FadeOutStartMusic();
        };
    }

    /// <summary>Streaming-Reihe; die Demo startet kein Edge und fragt keinen Proxy an.</summary>
    private static void AttachStreaming(ConsoleContext context, MainWindow window)
    {
        IStreamingLauncher launcher = context.IsDemo ? new DemoStreamingLauncher(context) : new StreamingLauncher(context, window);
        context.IsStreaming = () => launcher.IsStreaming;
        context.StopStreaming = launcher.StopAsync;
        var streamingRow = new StreamingRowSource(context, launcher);
        context.HomeRows.Add(streamingRow);
        context.ShowHiddenStreamingTiles = () =>
        {
            context.Settings.Streaming.HiddenTiles = [];
            context.SaveSettings();
            streamingRow.Refresh();
        };
    }

    /// <summary>Texteingabe über das Blatt; die Tastatur über Spielen nur außerhalb der Demo, weil sie echte Tasten sendet.</summary>
    private static void AttachKeyboard(ConsoleContext context)
    {
        context.PromptText = request => context.Navigator.ShowSheet(new TextPromptSheet(context, request));
        if (!context.IsDemo) context.Keyboard = new KeyboardWindow(context);
    }

    /// <summary>Handy-Tastatur; in der Demo ohne Server, weil er einen Port im Heimnetz öffnet.</summary>
    private static void AttachPhoneKeyboard(ConsoleContext context, MainWindow window)
    {
        if (context.IsDemo)
        {
            context.SetPhoneKeyboard = on => SavePhoneKeyboardEnabled(context, on);
            context.ShowPhonePairing = () => context.Navigator.ShowSheet(new PhonePairingSheet(context, DemoPhonePairing.Code, DemoPhonePairing.Address));
            return;
        }
        var server = new PhoneKeyboardServer(context, window.Dispatcher);
        server.Paired += () => OnPhonePaired(context);
        context.SetPhoneKeyboard = on =>
        {
            if (on) server.Start();
            else server.Stop();
            SavePhoneKeyboardEnabled(context, server.IsRunning);
        };
        context.ShowPhonePairing = () => ShowPhonePairing(context, server);
        if (context.Settings.System.PhoneKeyboardEnabled) server.Start();
        window.Closed += (_, _) => server.Stop();
    }

    /// <summary>Koppeln heißt, die Handy-Tastatur benutzen zu wollen; deshalb schaltet es sie bei Bedarf ein.</summary>
    private static void ShowPhonePairing(ConsoleContext context, PhoneKeyboardServer server)
    {
        if (!server.IsRunning) context.SetPhoneKeyboard?.Invoke(true);
        if (!server.IsRunning) return;
        if (LanAddress.Find() is not { } address)
        {
            context.Navigator.ShowToast("Kein Heimnetz", Icons.Warning, ToastKind.Warning);
            return;
        }
        string code = server.BeginPairing();
        context.Navigator.ShowSheet(new PhonePairingSheet(context, code, $"http://{address}:{server.Port}/", server.EndPairing));
    }

    private static void OnPhonePaired(ConsoleContext context)
    {
        if (context.Navigator.CurrentSheet is PhonePairingSheet) context.Navigator.CloseSheet();
        context.Navigator.ShowToast("Handy gekoppelt", Icons.Phone, ToastKind.Success);
    }

    private static void SavePhoneKeyboardEnabled(ConsoleContext context, bool on)
    {
        if (context.Settings.System.PhoneKeyboardEnabled == on) return;
        context.Settings.System.PhoneKeyboardEnabled = on;
        context.SaveSettings();
    }

    /// <summary>Overlay, Ein/Aus, Bildschirm aus, Desktop-Modus und Lautstärke; mit Demo ohne Registry, Monitor und Herunterfahren.</summary>
    private static void AttachSystem(ConsoleContext context, MainWindow window)
    {
        if (!context.IsDemo) context.Volume = new SystemVolume(context.Log);
        var blanker = new ScreenBlanker(context, window);
        context.IsScreenBlank = () => blanker.IsBlank;
        var actions = new SystemActions(context, blanker);
        var overlay = new HomeOverlay(context, window, actions);
        // Die Demo hat nicht immer den Fokus (Vorschau, Fenster daneben) und gilt trotzdem als vorn.
        context.IsConsoleInFront = () => context.IsDemo
            ? window.WindowState != WindowState.Minimized
            : overlay.IsOverConsole || Foreground.IsForeground(window);
        Action startDesktop = context.IsDemo
            ? () => context.Navigator.ShowToast("Desktop-Modus (Demo)", Icons.Desktop)
            : new DesktopMode(context, window).Start;
        // Die Konsole bleibt im Desktop-Modus offen; ohne Ausblenden liefe die Startmusik unter dem Explorer weiter.
        context.StartDesktopMode = () =>
        {
            context.FadeOutStartMusic();
            startDesktop();
        };
        context.ShowPowerMenu = () => context.Navigator.ShowSheet(new PowerSheet(context, actions));
        context.HomePressed = () =>
        {
            // Home weckt einen schwarzen Bildschirm nur auf, statt gleich das Overlay zu öffnen.
            if (blanker.IsBlank) blanker.Wake();
            else overlay.Toggle();
        };
        if (context.IsDemo) return;
        var idle = new IdleService(context, window, blanker);
        idle.Start();
    }

    /// <summary>Updates über GitHub; die Demo fragt nichts an und startet nichts neu.</summary>
    private static void AttachUpdates(ConsoleContext context, MainWindow window)
    {
        if (context.IsDemo) return;
        context.Updates = new UpdateService(context.Paths, context.Settings.System, context.Log);
        new AutoUpdater(context, window).Start();
    }
}
