using System.Text.Json.Serialization;
using Jarvis.Core.Input;
using Jarvis.Core.Library;

namespace Jarvis.Core.Settings;

/// <summary>Alle Einstellungen der Konsole mit ihren Standardwerten (settings.json).</summary>
public sealed class ConsoleSettings : IJsonOnDeserialized
{
    public InputSettings Input { get; set; } = new();
    public SoundSettings Sound { get; set; } = new();
    public DisplaySettings Display { get; set; } = new();
    public BrowserSettings Browser { get; set; } = new();
    public VpnSettings Vpn { get; set; } = new();
    public LibrarySettings Library { get; set; } = new();
    public StreamingSettings Streaming { get; set; } = new();
    public PowerSettings Power { get; set; } = new();
    public SystemSettings System { get; set; } = new();
    public IntroSettings Intro { get; set; } = new();
    public PetSettings Pet { get; set; } = new();

    /// <summary>Ein von Hand auf null gesetzter Bereich bekommt seine Standardwerte, statt jeden Start abstürzen zu lassen.</summary>
    void IJsonOnDeserialized.OnDeserialized()
    {
        Input ??= new();
        Sound ??= new();
        Display ??= new();
        Browser ??= new();
        Vpn ??= new();
        Library ??= new();
        Streaming ??= new();
        Power ??= new();
        System ??= new();
        Intro ??= new();
        Pet ??= new();
    }
}

public enum JoyConMode
{
    /// <summary>Zwei Joy-Cons ergeben einen Controller.</summary>
    Combined,
    /// <summary>Jeder Joy-Con ist ein eigener Spieler (Party).</summary>
    Separate,
}

public sealed class InputSettings
{
    public ButtonLayout Layout { get; set; } = ButtonLayout.Nintendo;
    public JoyConMode JoyCons { get; set; } = JoyConMode.Combined;
    public bool UiSounds { get; set; } = true;
}

public sealed class SoundSettings
{
    /// <summary>Windows-ID des Ausgabegeräts; null = Windows-Standard nicht ändern.</summary>
    public string? OutputDeviceId { get; set; }
    public int LipSyncDelayMs { get; set; }
}

/// <summary>Farbfassung der Oberfläche: das Katzenzimmer am Abend oder am Tag.</summary>
public enum ConsoleLook
{
    Dark,
    Light,
}

public sealed class DisplaySettings
{
    public ConsoleLook Look { get; set; } = ConsoleLook.Dark;
    public int Width { get; set; } = 1920;
    public int Height { get; set; } = 1080;
    public int RefreshRate { get; set; } = 60;
}

public sealed class QuickTile
{
    public string Title { get; set; } = "";
    public string Url { get; set; } = "";
}

public sealed class BrowserSettings
{
    public string SearchEngine { get; set; } = "duckduckgo";
    /// <summary>Anfragen an bekannte Werbe- und Popup-Netze gar nicht erst laden.</summary>
    public bool BlockAds { get; set; } = true;
    public List<QuickTile> QuickTiles { get; set; } = DefaultQuickTiles();

    /// <summary>Die IP-Prüfseite steht vorn, weil sie die Abnahme (VPN-Adresse, WebRTC, DNS) in einem Schritt zeigt.</summary>
    public static List<QuickTile> DefaultQuickTiles() =>
    [
        new() { Title = "IP-Check", Url = "https://ipleak.net" },
        new() { Title = "Wikipedia", Url = "https://de.wikipedia.org" },
        new() { Title = "Twitch", Url = "https://www.twitch.tv" },
        new() { Title = "Reddit", Url = "https://www.reddit.com" },
    ];
}

public sealed class VpnSettings
{
    /// <summary>Land (ISO 3166-1 alpha-2), über das der Browser ins Netz geht.</summary>
    public string Country { get; set; } = "DE";
}

public sealed class ManualGame
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = "";
    public string Path { get; set; } = "";
    public string Arguments { get; set; } = "";
    public string? CoverPath { get; set; }
}

public sealed class LibrarySettings
{
    public List<GameSource> DisabledSources { get; set; } = [];
    public List<ManualGame> ManualGames { get; set; } = [];
    public string? RatioLauncherPath { get; set; }
    public string? MediaFolder { get; set; }

    public bool IsEnabled(GameSource source) => !DisabledSources.Contains(source);
}

public sealed class StreamingSettings
{
    /// <summary>Abweichungen vom Standard „VPN an/aus“ je Kachel (Schlüssel = Kachel-ID).</summary>
    public Dictionary<string, bool> VpnByTile { get; set; } = [];
    public Dictionary<string, string> ImageByTile { get; set; } = [];
    public List<string> HiddenTiles { get; set; } = [];
}

public sealed class PowerSettings
{
    public int IdleMinutes { get; set; } = 15;
}

public sealed class SystemSettings
{
    /// <summary>Sucht, lädt und installiert Updates von selbst; aus heißt: nur auf Knopfdruck.</summary>
    public bool CheckForUpdates { get; set; } = true;
    public string UpdateRepository { get; set; } = "ratioAI/Jarvis";
    public string UpdateTagPrefix { get; set; } = "v";
    public bool StartSteamSilently { get; set; } = true;
    /// <summary>Programme, die der Wächter beim Start mitstartet (ohne Explorer gibt es keinen Autostart).</summary>
    public List<string> AutostartPrograms { get; set; } = [];
    public bool PhoneKeyboardEnabled { get; set; }
    public int PhoneKeyboardPort { get; set; } = 47800;
    /// <summary>Kommando für Screenshots statt der Game Bar, z. B. für °rec; leer = Game Bar.</summary>
    public string? ScreenshotCommand { get; set; }
    public string? ClipCommand { get; set; }
}

public sealed class IntroSettings
{
    public bool IsEnabled { get; set; } = true;
    /// <summary>Eigene Musikdatei für das Intro; null = Intro ohne Musik, weil die Konsole kein Lied mitliefert.</summary>
    public string? MusicPath { get; set; }
    public int MusicVolumePercent { get; set; } = 80;
    /// <summary>Nach dem Start läuft das Lied auf dem Startbildschirm leise weiter, statt auszuklingen.</summary>
    public bool PlaysOnQuietly { get; set; } = true;
}

public sealed class PetSettings
{
    /// <summary>Wirkt nur, wenn der Ordner „pet“ mit Bildfolgen existiert; die Konsole bringt selbst keine mit.</summary>
    public bool IsEnabled { get; set; } = true;
}
