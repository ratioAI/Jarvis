using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Jarvis.App.Pages;
using Jarvis.Core.Intro;
using Jarvis.Core.Settings;

namespace Jarvis.App.Services;

/// <summary>
/// Lässt die Startmusik leise auf dem Startbildschirm laufen: nach dem Intro weiter, ohne Intro von selbst. Braucht etwas
/// anderes den Ton, blendet sie aus und gibt Gerät und Datei frei; danach geht sie an derselben Stelle weiter
/// (siehe <see cref="HomeMusicRule"/>). Läuft auf dem UI-Thread.
/// </summary>
public sealed class HomeMusic
{
    /// <summary>So laut im Vergleich zum Intro: gut zu hören, ohne sich vorzudrängen.</summary>
    private const double QuietLevel = 0.2;
    /// <summary>Schnurrt das Haustier, tritt die Musik zurück: Sonst ginge das leise Schnurren darin unter.</summary>
    private const double PurringLevel = 0.07;
    private static readonly TimeSpan PurringFade = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(0.5);
    private static readonly TimeSpan FadeOut = TimeSpan.FromSeconds(1.5);
    private static readonly TimeSpan FadeIn = TimeSpan.FromSeconds(4);

    private readonly ConsoleContext _context;
    private readonly HomeMusicRule _rule = new();
    private readonly DispatcherTimer _timer = new() { Interval = CheckInterval };
    private StartMusic? _music;
    /// <summary>Hier geht das Lied weiter, wenn es zurückkommt.</summary>
    private TimeSpan _resumeAt;
    private bool _isOpening;
    private double _level = QuietLevel;
    /// <summary>Zählt andere Lieder und Ausgabegeräte: Was währenddessen geöffnet wurde, ist dann schon überholt.</summary>
    private int _changes;

    public HomeMusic(ConsoleContext context, Window window)
    {
        _context = context;
        _timer.Tick += (_, _) => Check();
        window.Closed += (_, _) =>
        {
            _timer.Stop();
            _changes++;
            _music?.Dispose();
        };
    }

    private static TimeSpan Now => TimeSpan.FromMilliseconds(Environment.TickCount64);

    private IntroSettings Settings => _context.Settings.Intro;

    private bool IsWanted => Settings.PlaysOnQuietly && !string.IsNullOrEmpty(Settings.MusicPath);

    /// <summary>Ab jetzt läuft das Lied, sobald nichts dagegen spricht.</summary>
    public void Start() => _timer.Start();

    /// <summary>
    /// Übernimmt das Lied vom Intro und bringt es in <paramref name="length"/> auf die leise Lautstärke. Soll es nicht
    /// weiterlaufen, klingt es in dieser Zeit aus.
    /// </summary>
    public void TakeOver(StartMusic? music, TimeSpan length)
    {
        if (IsWanted && music is { IsEnding: false })
        {
            _music = music;
            music.SettleTo(_level, length);
        }
        else music?.FadeOut(length);
        Start();
    }

    /// <summary>Etwas mit eigenem Ton startet; mehrfach rufen ist harmlos.</summary>
    public void MakeRoom()
    {
        _rule.MakeRoom(Now);
        Stop();
    }

    /// <summary>Beginnt mit der neuen Datei von vorn.</summary>
    public void ChangeTrack()
    {
        _changes++;
        Stop();
        _resumeAt = TimeSpan.Zero;
    }

    /// <summary>Holt die Musik auf das neue Ausgabegerät; geöffnet bleibt sie sonst auf dem alten.</summary>
    public void ChangeOutput()
    {
        _changes++;
        Stop();
    }

    public void SetVolume(int percent) => _music?.SetVolume(percent);

    public void SoftenForPurring(bool isPurring)
    {
        _level = isPurring ? PurringLevel : QuietLevel;
        _music?.SettleTo(_level, PurringFade);
    }

    private void Check()
    {
        // Von selbst endet das Lied nie; dann ist das Gerät weg oder die Datei beschädigt.
        if (_music is { IsEnding: true })
        {
            _music = null;
            _resumeAt = TimeSpan.Zero;
            _rule.ReportFailure(Now);
        }
        if (!_rule.ShouldPlay(Now, ReadSituation(), isPlaying: _music is not null)) Stop();
        else if (_music is null && !_isOpening) _ = ReturnAsync();
    }

    private MusicSituation ReadSituation() => new(
        IsWanted: IsWanted,
        IsConsoleInFront: _context.IsConsoleInFront(),
        IsScreenBlank: _context.IsScreenBlank(),
        // In der Demo startet kein Spiel, deshalb braucht auch keines den Ton.
        IsGameRunning: !_context.IsDemo && _context.Launcher.RunningGame is not null,
        IsStreaming: _context.IsStreaming(),
        IsBrowserHeard: _context.Navigator.CurrentPage is BrowserPage || _context.Browser.IsPlayingSound);

    private void Stop()
    {
        if (_music is not { } music) return;
        _music = null;
        _resumeAt = music.FilePosition;
        music.FadeOut(FadeOut);
    }

    private async Task ReturnAsync()
    {
        string? path = Settings.MusicPath;
        int volume = Settings.MusicVolumePercent, changes = _changes;
        var at = _resumeAt;
        _isOpening = true;
        StartMusic? music = null;
        try
        {
            music = await Task.Run(() => StartMusic.TryReopen(path, volume, at, _context.Log));
        }
        // Bewusst jede Ausnahme, wie beim Laden für das Intro: Erwartbare Fehler fängt TryReopen selbst ab, ein Fehler im
        // Code gehört ins Protokoll und darf die Konsole nicht beenden.
        catch (Exception ex)
        {
            _context.Log.Write($"Musik auf dem Startbildschirm: {ex}");
        }
        finally
        {
            _isOpening = false;
        }
        // Während des Öffnens kann sich alles geändert haben; dann entscheidet der nächste Takt neu.
        if (changes != _changes || !_rule.ShouldPlay(Now, ReadSituation(), isPlaying: true))
        {
            music?.Dispose();
            return;
        }
        if (music is null)
        {
            _rule.ReportFailure(Now);
            return;
        }
        _music = music;
        music.SetVolume(Settings.MusicVolumePercent);
        music.Play();
        music.SettleTo(_level, FadeIn);
    }
}
