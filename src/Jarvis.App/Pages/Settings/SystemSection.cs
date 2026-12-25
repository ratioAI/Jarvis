using System.Collections.Generic;
using System.IO;
using Jarvis.App.Controls;
using Jarvis.App.Services;
using Jarvis.App.Theme;
using Jarvis.Core.Settings;

namespace Jarvis.App.Pages.Settings;

/// <summary>System: Version und Updates, Desktop-Modus, Handy-Tastatur, Bildschirm-aus-Zeit, Steam beim Start und Haustier.</summary>
public sealed class SystemSection : SettingsSection
{
    private const string UpdateKey = "updates";
    private const string UnsignedInfo = "Die Konsole installiert nur Updates mit gültiger Signatur.";
    private const string RestartInfo = "Kommt, sobald Jarvis drei Minuten unbenutzt auf dem Startbildschirm steht, sonst beim nächsten Anmelden.";
    private const string ManualRestartInfo = "Der Wächter spielt das Update beim nächsten Anmelden ein.";
    private const string AutoUpdateInfo = "Jarvis sucht nach dem Start und dann alle zwei Stunden. Beim Spielen und Streaming lädt es nichts und startet nicht neu.";
    private const string DesktopInfo = "Windows-Desktop mit Explorer. Zurück mit der Home-Taste oder der Verknüpfung „Jarvis“.";
    private const string PhoneInfo = "Text auf dem Handy tippen, das im selben WLAN ist. Die Konsole öffnet dafür einen Port nur fürs Heimnetz.";
    private const string AdBlockInfo = "Lädt nichts von bekannten Werbe- und Popup-Netzen. Werbung, die von der Seite selbst kommt, etwa bei YouTube, bleibt.";
    private const string IdleInfo = "Nur im Menü; während Spielen und Streaming bleibt das Bild an.";
    private const string SteamInfo = "Der Wächter startet Steam beim Anmelden im Hintergrund.";
    private const string PetInfo = "Sitzt auf dem Startbildschirm. Seine Bilder liegen im Ordner „pet“ neben den Einstellungen.";

    /// <summary>0 heißt „Nie“ und steht deshalb ganz rechts.</summary>
    private static readonly int[] IdleChoices = [5, 10, 15, 30, 60, 0];

    public SystemSection(ConsoleContext context) : base(context)
    {
    }

    public override string Title => "System";
    public override string Glyph => Icons.Settings;

    public override IEnumerable<SettingRow> BuildRows()
    {
        var system = Context.Settings.System;
        yield return SettingRow.Info("version", "Version", Context.Updates.CurrentVersion.ToString());
        yield return UpdateRow();
        yield return SettingRow.Toggle("updatecheck", "Updates automatisch installieren", () => system.CheckForUpdates, isOn =>
        {
            system.CheckForUpdates = isOn;
            Context.SaveSettings();
            RaiseRowsChanged();
        }).WithInfo(AutoUpdateInfo);
        if (Context.StartDesktopMode is { } startDesktop)
            yield return SettingRow.Action("desktop", "Desktop-Modus", null, "Starten", startDesktop).WithInfo(DesktopInfo);
        foreach (var row in PhoneRows()) yield return row;
        if (Context.ShowHiddenStreamingTiles is { } showHidden && Context.Settings.Streaming.HiddenTiles.Count > 0)
        {
            yield return SettingRow.Action("streamhidden", "Ausgeblendete Streaming-Kacheln",
                Context.Settings.Streaming.HiddenTiles.Count.ToString(), "Einblenden", () =>
                {
                    showHidden();
                    RaiseRowsChanged();
                });
        }
        var browser = Context.Settings.Browser;
        yield return SettingRow.Toggle("adblock", "Werbung im Browser blockieren", () => browser.BlockAds, isOn =>
        {
            browser.BlockAds = isOn;
            Context.SaveSettings();
        }).WithInfo(AdBlockInfo);
        yield return IdleRow();
        yield return SettingRow.Toggle("steam", "Steam beim Start", () => system.StartSteamSilently, isOn =>
        {
            system.StartSteamSilently = isOn;
            Context.SaveSettings();
        }).WithInfo(SteamInfo);
        // Die Konsole bringt kein Haustier mit; ohne den Ordner mit seinen Bildern gäbe es hier nichts zu schalten.
        if (Directory.Exists(Context.Paths.PetDirectory))
        {
            var pet = Context.Settings.Pet;
            yield return SettingRow.Toggle("pet", "Haustier", () => pet.IsEnabled, isOn =>
            {
                pet.IsEnabled = isOn;
                Context.SaveSettings();
                _ = Context.ReloadPet?.Invoke();
            }).WithInfo(PetInfo);
        }
    }

    protected override void OnActivated() => Context.Updates.Changed += RaiseRowsChanged;

    protected override void OnDeactivated() => Context.Updates.Changed -= RaiseRowsChanged;

    private SettingRow UpdateRow()
    {
        var updates = Context.Updates;
        string version = updates.AvailableVersion?.ToString() ?? "";
        return updates.State switch
        {
            UpdateState.Checking => SettingRow.Info(UpdateKey, "Nach Updates suchen", "Läuft …"),
            UpdateState.Downloading => SettingRow.Info(UpdateKey, "Update herunterladen", $"{updates.DownloadPercent} %"),
            UpdateState.ReadyAfterRestart => SettingRow.Info(UpdateKey, $"Update {version}", "Neustart nötig")
                .WithInfo(Context.Settings.System.CheckForUpdates ? RestartInfo : ManualRestartInfo),
            UpdateState.Available when updates.CanInstall =>
                SettingRow.Action(UpdateKey, "Update herunterladen", version, "Laden", () => _ = updates.DownloadAsync()),
            UpdateState.Available =>
                SettingRow.Action(UpdateKey, "Nach Updates suchen", updates.Problem ?? $"{version} verfügbar", "Suchen", CheckForUpdates).WithInfo(UnsignedInfo),
            _ => SettingRow.Action(UpdateKey, "Nach Updates suchen", CheckResultText(updates), "Suchen", CheckForUpdates),
        };
    }

    private static string CheckResultText(IUpdateService updates) => updates.State switch
    {
        UpdateState.UpToDate => "Aktuell",
        UpdateState.Failed => updates.Problem ?? "Fehlgeschlagen",
        _ => "–",
    };

    private void CheckForUpdates() => _ = Context.Updates.CheckAsync();

    /// <summary>Den Zustand führt das Tastaturmodul in den Einstellungen; die Zeile liest ihn nur.</summary>
    private IEnumerable<SettingRow> PhoneRows()
    {
        if (Context.SetPhoneKeyboard is not { } setPhoneKeyboard) yield break;
        var system = Context.Settings.System;
        yield return SettingRow.Toggle("phone", "Handy-Tastatur", () => system.PhoneKeyboardEnabled, isOn =>
        {
            setPhoneKeyboard(isOn);
            RaiseRowsChanged();
        }).WithInfo(PhoneInfo);
        if (system.PhoneKeyboardEnabled && Context.ShowPhonePairing is { } showPairing)
            yield return SettingRow.Action("phonepair", "Handy koppeln", null, "Koppeln", showPairing);
    }

    private SettingRow IdleRow()
    {
        var power = Context.Settings.Power;
        int minutes = power.IdleMinutes <= 0 ? 0 : power.IdleMinutes;
        var list = ChoiceList.AtNearest(IdleChoices, minutes, m => m <= 0 ? double.MaxValue : m);
        var choice = new SettingChoice<int>(list, m => m <= 0 ? "Nie" : $"{m} min", m =>
        {
            power.IdleMinutes = m;
            Context.SaveSettings();
        });
        return SettingRow.Choice("idle", "Bildschirm aus nach", choice).WithInfo(IdleInfo);
    }
}
