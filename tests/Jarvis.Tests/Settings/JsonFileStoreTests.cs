using Jarvis.Core.Input;
using Jarvis.Core.Settings;

namespace Jarvis.Tests.Settings;

public sealed class JsonFileStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "jarvis-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void JsonFileStore_RoundTrip()
    {
        var store = new JsonFileStore<ConsoleSettings>(Path.Combine(_dir, "settings.json"));
        var settings = new ConsoleSettings();
        settings.Input.Layout = ButtonLayout.Xbox;
        settings.Vpn.Country = "NL";
        store.Save(settings);

        var loaded = store.Load();
        Assert.Equal(ButtonLayout.Xbox, loaded.Input.Layout);
        Assert.Equal("NL", loaded.Vpn.Country);
        Assert.Null(store.LastProblem);
        Assert.Contains("\"xbox\"", File.ReadAllText(store.FilePath));
    }

    [Fact]
    public void JsonFileStore_MissingFileGivesDefaults()
    {
        var store = new JsonFileStore<ConsoleSettings>(Path.Combine(_dir, "fehlt.json"));
        var loaded = store.Load();
        Assert.Equal(15, loaded.Power.IdleMinutes);
        Assert.Equal("ipleak.net", new Uri(loaded.Browser.QuickTiles[0].Url).Host);
    }

    [Fact]
    public void JsonFileStore_CorruptFileFallsBackAndKeepsCopy()
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "settings.json");
        File.WriteAllText(path, "{ \"input\": { \"layout\": ");
        var store = new JsonFileStore<ConsoleSettings>(path);

        var loaded = store.Load();

        Assert.Equal(ButtonLayout.Nintendo, loaded.Input.Layout);
        Assert.NotNull(store.LastProblem);
        Assert.True(File.Exists(path + ".bad"));
    }

    [Fact]
    public void JsonFileStore_UnknownEnumValueFallsBack()
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "settings.json");
        File.WriteAllText(path, "{ \"input\": { \"layout\": \"gamecube\" } }");
        var loaded = new JsonFileStore<ConsoleSettings>(path).Load();
        Assert.Equal(ButtonLayout.Nintendo, loaded.Input.Layout);
    }

    [Fact]
    public void JsonFileStore_UnreadableFileFallsBackWithoutBadCopy()
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "settings.json");
        File.WriteAllText(path, "{ \"input\": { \"layout\": \"xbox\" } }");
        var store = new JsonFileStore<ConsoleSettings>(path);

        // Eine exklusiv geöffnete Datei steht für Virenscanner oder Sicherung, die sie gerade sperren.
        using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            var loaded = store.Load();
            Assert.Equal(ButtonLayout.Nintendo, loaded.Input.Layout);
        }

        Assert.NotNull(store.LastProblem);
        Assert.False(File.Exists(path + ".bad"));
    }

    [Fact]
    public void JsonFileStore_NullSectionGetsDefaults()
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "settings.json");
        File.WriteAllText(path, "{ \"system\": null, \"power\": null, \"vpn\": { \"country\": \"NL\" } }");

        var loaded = new JsonFileStore<ConsoleSettings>(path).Load();

        Assert.NotNull(loaded.System);
        Assert.Equal(15, loaded.Power.IdleMinutes);
        Assert.Equal("NL", loaded.Vpn.Country);
    }

    [Fact]
    public void PetSettings_DefaultsToOn_AndSurvivesNull()
    {
        Assert.True(new ConsoleSettings().Pet.IsEnabled);

        Directory.CreateDirectory(_dir);
        (string Json, bool Expected)[] cases =
        [
            ("{ }", true),
            ("{ \"pet\": null }", true),
            ("{ \"pet\": { \"isEnabled\": false } }", false),
        ];
        foreach (var (json, expected) in cases)
        {
            var path = Path.Combine(_dir, "haustier.json");
            File.WriteAllText(path, json);
            Assert.Equal(expected, new JsonFileStore<ConsoleSettings>(path).Load().Pet.IsEnabled);
        }
    }

    [Fact]
    public void IntroSettings_Defaults()
    {
        var fresh = new ConsoleSettings();
        Assert.True(fresh.Intro.IsEnabled);
        Assert.Equal(80, fresh.Intro.MusicVolumePercent);
        Assert.Null(fresh.Intro.MusicPath);

        // Ältere Dateien kennen den Bereich nicht, und von Hand gelöscht steht er auf null; beides darf nicht abstürzen.
        Directory.CreateDirectory(_dir);
        var withoutIntro = Path.Combine(_dir, "ohne-intro.json");
        File.WriteAllText(withoutIntro, "{ \"vpn\": { \"country\": \"NL\" } }");
        var nullIntro = Path.Combine(_dir, "intro-null.json");
        File.WriteAllText(nullIntro, "{ \"intro\": null }");

        foreach (var path in new[] { withoutIntro, nullIntro })
        {
            var loaded = new JsonFileStore<ConsoleSettings>(path).Load();
            Assert.True(loaded.Intro.IsEnabled);
            Assert.Equal(80, loaded.Intro.MusicVolumePercent);
            Assert.True(loaded.Intro.PlaysOnQuietly);
            Assert.Null(loaded.Intro.MusicPath);
        }
    }

    [Fact]
    public void Look_IsDarkUntilChosenOtherwise()
    {
        Assert.Equal(ConsoleLook.Dark, new ConsoleSettings().Display.Look);

        // Eine Datei von vor dem Umschalter behält ihre Bildschirmwerte und bekommt die dunkle Fassung.
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "ohne-look.json");
        File.WriteAllText(path, "{ \"display\": { \"refreshRate\": 120 } }");
        var store = new JsonFileStore<ConsoleSettings>(path);
        var loaded = store.Load();
        Assert.Equal(ConsoleLook.Dark, loaded.Display.Look);
        Assert.Equal(120, loaded.Display.RefreshRate);

        loaded.Display.Look = ConsoleLook.Light;
        store.Save(loaded);
        Assert.Equal(ConsoleLook.Light, store.Load().Display.Look);
        Assert.Contains("\"light\"", File.ReadAllText(path));
    }

    [Fact]
    public void JsonFileStore_SaveLeavesNoTempFile()
    {
        var path = Path.Combine(_dir, "settings.json");
        new JsonFileStore<ConsoleSettings>(path).Save(new ConsoleSettings());
        Assert.False(File.Exists(path + ".tmp"));
    }
}
