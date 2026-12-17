using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Jarvis.App.Controls;
using Jarvis.App.Services;
using Jarvis.App.Shell;
using Jarvis.App.Theme;
using Jarvis.Core.Settings;

namespace Jarvis.App.Pages.Settings;

/// <summary>
/// Ton: Ausgabegerät, Lautstärke, Lippensynchron-Verzögerung (über Equalizer APO), Klänge der Oberfläche und das Intro
/// mit eigener Startmusik.
/// </summary>
public sealed class SoundSection : SettingsSection
{
    public const int LipSyncMaxMs = 500;
    public const int LipSyncStepMs = 10;
    private const int MusicVolumeMaxPercent = 100;
    private const int MusicVolumeStepPercent = 10;
    /// <summary>Länger passt die Begrüßung nicht mehr in eine Zeile unter dem Schriftzug des Intros.</summary>
    private const int MaxGreetingNameLength = 40;
    private const string LipSyncInfo =
        "Verzögert den Ton, bis er zum Bild des Beamers passt. Das übernimmt Equalizer APO; den Wert trägt setup-jarvis.ps1 dort ein.";
    private const string StartMusicInfo =
        "Eigene Musikdatei für das Intro; die Konsole bringt kein Lied mit. Ohne Datei läuft das Intro still.";

    /// <summary>Formate, die Media Foundation ohne Zusatzcodec abspielt; kopiergeschützte Dateien (.m4p) spielt es nicht.</summary>
    private static readonly IReadOnlyList<string> MusicExtensions = [".mp3", ".m4a", ".wav", ".wma", ".aac", ".flac"];

    private readonly IAudioDevices _audio;
    private readonly IEqualizerApo _equalizer;
    private bool _hasShownEqualizerHint;

    public SoundSection(ConsoleContext context, IAudioDevices audio, IEqualizerApo equalizer) : base(context)
    {
        _audio = audio;
        _equalizer = equalizer;
    }

    public override string Title => "Ton";
    public override string Glyph => Icons.Speaker;

    public override IEnumerable<SettingRow> BuildRows()
    {
        yield return OutputRow();
        yield return VolumeRow();
        yield return LipSyncRow();
        yield return SettingRow.Toggle("sounds", "Klänge", () => Context.Settings.Input.UiSounds, SetUiSounds);
        yield return SettingRow.Toggle("intro", "Intro beim Start", () => Context.Settings.Intro.IsEnabled, SetIntroEnabled);
        yield return StartMusicRow();
        yield return MusicVolumeRow();
        if (Context.PromptText is { } prompt) yield return GreetingNameRow(prompt);
    }

    /// <summary>Der Hinweis zu Equalizer APO kommt einmal pro Besuch, nicht bei jedem Druck aufs Steuerkreuz.</summary>
    protected override void OnActivated() => _hasShownEqualizerHint = false;

    private SettingRow OutputRow()
    {
        var devices = _audio.ListOutputs();
        if (devices.Count == 0) return SettingRow.Info("output", "Ausgabegerät", "Keins");
        string? currentId = _audio.DefaultOutputId();
        int index = devices.Select(d => d.Id).ToList().IndexOf(currentId ?? "");
        var choice = new SettingChoice<AudioDevice>(new ChoiceList<AudioDevice>(devices, index), d => d.Name, SetOutput);
        return SettingRow.Choice("output", "Ausgabegerät", choice);
    }

    private SettingRow VolumeRow()
    {
        if (Context.Volume.Read() is not { } state) return SettingRow.Info("volume", "Lautstärke", "–");
        return SettingRow.Choice("volume", "Lautstärke", new VolumeChoice(Context.Volume, state));
    }

    private SettingRow LipSyncRow()
    {
        var values = ChoiceList.Range(0, LipSyncMaxMs, LipSyncStepMs);
        var list = ChoiceList.AtNearest(values, Context.Settings.Sound.LipSyncDelayMs);
        var choice = new SettingChoice<int>(list, ms => $"{ms} ms", SetLipSync);
        return SettingRow.Choice("lipsync", "Lippensynchron", choice).WithInfo(LipSyncInfo);
    }

    private SettingRow StartMusicRow()
    {
        string? path = Context.Settings.Intro.MusicPath;
        string value = string.IsNullOrEmpty(path) ? "–" : Path.GetFileName(path);
        return SettingRow.Action("startmusic", "Startmusik", value, "Wählen", PickStartMusic).WithInfo(StartMusicInfo);
    }

    private SettingRow MusicVolumeRow()
    {
        var values = ChoiceList.Range(0, MusicVolumeMaxPercent, MusicVolumeStepPercent);
        var list = ChoiceList.AtNearest(values, Context.Settings.Intro.MusicVolumePercent);
        var choice = new SettingChoice<int>(list, percent => $"{percent} %", SetMusicVolume);
        return SettingRow.Choice("musicvolume", "Musiklautstärke", choice);
    }

    private SettingRow GreetingNameRow(Action<TextPromptRequest> prompt)
    {
        string? name = Context.Settings.Intro.GreetingName;
        var request = new TextPromptRequest("Name für die Begrüßung", name ?? "", IsPassword: false, SetGreetingName);
        string value = string.IsNullOrWhiteSpace(name) ? "–" : name;
        return SettingRow.Action("greetingname", "Name für die Begrüßung", value, "Ändern", () => prompt(request));
    }

    private void SetOutput(AudioDevice device)
    {
        if (_audio.SetDefaultOutput(device.Id))
        {
            Context.Settings.Sound.OutputDeviceId = device.Id;
            Context.SaveSettings();
        }
        else
        {
            ShowError("Ausgabegerät nicht umgestellt", Icons.Speaker);
        }
        // Die Lautstärke gehört zum Gerät, und bei einem Fehler soll die Zeile wieder das echte Gerät zeigen.
        RaiseRowsChanged();
    }

    private void SetLipSync(int delayMs)
    {
        Context.Settings.Sound.LipSyncDelayMs = delayMs;
        Context.SaveSettings();
        if (_equalizer.TrySetDelay(delayMs) || _hasShownEqualizerHint) return;
        _hasShownEqualizerHint = true;
        // Meist darf das Konto die Datei nicht ändern; gespeichert ist der Wert trotzdem, das Setup übernimmt ihn.
        Context.Navigator.ShowToast("Wirkt nach setup-jarvis.ps1", Icons.Info, ToastKind.Info);
    }

    private void SetUiSounds(bool isOn)
    {
        Context.Settings.Input.UiSounds = isOn;
        Context.Sounds.Enabled = isOn && !Context.ReduceMotion;
        Context.SaveSettings();
    }

    private void SetIntroEnabled(bool isOn)
    {
        Context.Settings.Intro.IsEnabled = isOn;
        Context.SaveSettings();
    }

    /// <summary>Die Dateiauswahl ist eine eigene Seite; nach der Rückkehr baut der Bereich seine Zeilen mit der neuen Datei.</summary>
    private void PickStartMusic()
    {
        var startFolder = LibraryModule.StartFolder(Context, Environment.SpecialFolder.MyMusic);
        Context.Navigator.Navigate(new FilePickerPage(Context, "Startmusik wählen", MusicExtensions, startFolder, SetStartMusic));
    }

    /// <summary>Ohne Wahl zurück heißt, die Musik soll weg; das geschieht aber erst nach Rückfrage, weil B oft nur ein Versehen ist.</summary>
    private void SetStartMusic(string? path)
    {
        if (path is not null)
        {
            StoreStartMusic(path);
            return;
        }
        if (Context.Settings.Intro.MusicPath is null) return;
        var navigator = Context.Navigator;
        navigator.ShowSheet(new ConfirmSheet(Context, "Startmusik entfernen?",
            onYes: () =>
            {
                navigator.CloseSheet();
                StoreStartMusic(null);
            },
            onNo: navigator.CloseSheet));
    }

    private void StoreStartMusic(string? path)
    {
        Context.Settings.Intro.MusicPath = path;
        Context.SaveSettings();
        RaiseRowsChanged();
    }

    /// <summary>Gilt ab dem nächsten Start, weil die Lautstärke beim Öffnen der Musik festgelegt wird.</summary>
    private void SetMusicVolume(int percent)
    {
        Context.Settings.Intro.MusicVolumePercent = percent;
        Context.SaveSettings();
    }

    /// <summary>Leer heißt Begrüßung nur nach Tageszeit; Abbrechen lässt den Namen, wie er war.</summary>
    private void SetGreetingName(string? text)
    {
        if (text is null) return;
        var name = text.Trim();
        if (name.Length > MaxGreetingNameLength)
        {
            ShowError("Name zu lang", Icons.Warning);
            return;
        }
        Context.Settings.Intro.GreetingName = name.Length == 0 ? null : name;
        Context.SaveSettings();
        RaiseRowsChanged();
    }
}
