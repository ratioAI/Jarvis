using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Jarvis.App.Pages.Home;
using Jarvis.App.Services;
using Jarvis.App.Shell;
using Jarvis.App.Windows;
using Jarvis.Core.Pet;

namespace Jarvis.App.Pet;

/// <summary>
/// Spielt das Haustier auf dem Startbildschirm ab: fragt im Takt das <see cref="PetBrain"/>, welches Bild jetzt zu sehen
/// ist, und zeigt es. Die Bilder liegen im Ordner „pet“ der Konsole; fehlt er oder ist etwas darin beschädigt, bleibt
/// das Haustier weg und der Grund steht im Protokoll.
/// </summary>
public sealed class PetPlayer
{
    /// <summary>Reicht für die 64 Bilder der Sitz-Schleife (193 MB) und fünfzehn weitere; alle Folgen zusammen wären 2,8 GB.</summary>
    private const long CacheBytes = 240L * 1024 * 1024;
    /// <summary>So viele Bilder werden vorab dekodiert: eine halbe Sekunde.</summary>
    private const int ReadAhead = 6;
    /// <summary>Ist das Haustier nicht zu sehen, reicht ein Blick je Sekunde, ob es zurückkommt.</summary>
    private static readonly TimeSpan AwayInterval = TimeSpan.FromSeconds(1);

    private readonly ConsoleContext _context;
    private readonly MainWindow _window;
    private readonly DispatcherTimer _timer = new();

    private PetBrain? _brain;
    private PetFrames? _frames;
    private TimeSpan _frameInterval;
    private bool _isAway;
    /// <summary>Zählt jedes Laden: Schaltet jemand schnell aus und an, verwirft das ältere Laden sein Ergebnis.</summary>
    private int _loads;

    public PetPlayer(ConsoleContext context, MainWindow window)
    {
        _context = context;
        _window = window;
        _timer.Tick += (_, _) => Tick();
        context.Input.AnyInput += () => _brain?.Input(DateTimeOffset.Now);
        window.ToastShown += visibleFor => _brain?.ToastShown(DateTimeOffset.Now, visibleFor);
    }

    /// <summary>Liest den Ordner neu ein: beim Start und nach dem Schalter in den Einstellungen.</summary>
    // Über den Dispatcher, damit nach jedem Warten wieder der UI-Thread dran ist, egal von wo der Aufruf kommt.
    public Task ReloadAsync() => _window.Dispatcher.InvokeAsync(LoadAsync).Task.Unwrap();

    private async Task LoadAsync()
    {
        int load = ++_loads;
        Stop();
        if (!_context.Settings.Pet.IsEnabled) return;
        try
        {
            string folder = _context.Paths.PetDirectory;
            var (manifest, problem) = await Task.Run(() =>
            {
                var loaded = PetManifest.TryLoad(folder, out string reason);
                return (loaded, reason);
            });
            if (load != _loads) return;
            if (manifest is null)
            {
                _context.Log.Write($"Haustier nicht geladen: {problem}");
                return;
            }

            PetFrames? frames = null;
            frames = new PetFrames(folder, manifest, CacheBytes,
                reason => _window.Dispatcher.BeginInvoke(() => OnDamaged(frames, reason)));
            _frames = frames;
            _brain = new PetBrain(manifest, _context.Settings.Power, Random.Shared.NextDouble, DateTimeOffset.Now);
            _frameInterval = TimeSpan.FromSeconds(0.5 / manifest.Fps);
            _window.Pet.Place(manifest);

            // Das erste Bild liegt bereit, bevor der Takt beginnt: Das Haustier erscheint nicht erst nach einem leeren Moment.
            frames.Prepare([new PetFrame(PetClips.Sit, 1)]);
            await frames.WhenIdle();
            if (load != _loads || _frames != frames) return;

            _context.Log.Write($"Haustier geladen: {manifest.Clips.Count} Folgen");
            _isAway = false;
            Tick();
            if (_frames != frames) return;
            _timer.Start();
        }
        // Bewusst jede Ausnahme, wie beim Laden der Startmusik: Erwartbare Fehler fängt TryLoad selbst ab. Was hier ankommt,
        // ist ein Fehler im Code; er gehört ins Protokoll und darf die Konsole nicht beenden.
        catch (Exception ex)
        {
            if (load == _loads) GiveUp(ex.ToString());
        }
    }

    private void Tick()
    {
        if (_brain is not { } brain || _frames is not { } frames) return;
        try
        {
            if (brain.Advance(DateTimeOffset.Now, Situation()) is not { } picture)
            {
                if (!_isAway)
                {
                    _isAway = true;
                    _window.Pet.Hide();
                    frames.Clear();
                }
                _timer.Interval = AwayInterval;
                return;
            }
            _isAway = false;
            _timer.Interval = _frameInterval;
            // Ohne Bewegung (Vorschau) bleibt es beim ersten Bild der Sitz-Schleife, damit jedes Vorschaubild gleich aussieht.
            if (_context.ReduceMotion) picture = new PetPicture(new PetFrame(PetClips.Sit, 1), null, 1);

            BitmapSource? under = picture.Under is { } below ? frames.TryGet(below) : null;
            // Fehlt das Bild noch, bleibt stehen, was zu sehen ist: Die Bilduhr wartet nie auf das Dekodieren.
            if (frames.TryGet(picture.Frame) is { } top) _window.Pet.Show(picture.Frame, top, under, picture.Mix, frames.TryGet);

            var wanted = new List<PetFrame> { picture.Frame };
            if (picture.Under is { } keep) wanted.Add(keep);
            wanted.AddRange(brain.Upcoming(ReadAhead));
            wanted.AddRange(frames.BallFor(wanted));
            frames.Prepare(wanted);
        }
        // Bewusst jede Ausnahme: Der Takt läuft, solange die Konsole läuft. Ein Fehler hier würde sie beenden,
        // und der Wächter startete sie in einer Schleife neu.
        catch (Exception ex)
        {
            GiveUp(ex.ToString());
        }
    }

    private PetSituation Situation() => new(
        IsHomeShown: _context.Navigator.CurrentPage is HomePage && !_context.Input.Intro.IsActive,
        IsGameRunning: _context.Launcher.RunningGame is not null,
        IsStreaming: _context.IsStreaming(),
        // Die Demo hat nicht immer den Fokus (Vorschau, Fenster daneben) und soll das Haustier trotzdem zeigen.
        IsConsoleInFront: _context.IsDemo || Foreground.IsForeground(_window),
        IsScreenBlank: _context.IsScreenBlank());

    private void OnDamaged(PetFrames? frames, string reason)
    {
        if (frames is not null && frames == _frames) GiveUp(reason);
    }

    /// <summary>Blendet das Haustier bis zum nächsten Laden aus und schreibt den Grund ins Protokoll.</summary>
    private void GiveUp(string reason)
    {
        Stop();
        _context.Log.Write($"Haustier ausgeblendet: {reason}");
    }

    private void Stop()
    {
        _timer.Stop();
        _window.Pet.Hide();
        _frames?.Dispose();
        _frames = null;
        _brain = null;
    }
}
