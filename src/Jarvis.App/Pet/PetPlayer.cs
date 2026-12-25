using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Threading;
using Jarvis.App.Pages.Home;
using Jarvis.App.Services;
using Jarvis.App.Shell;
using Jarvis.Core.Pet;
using Jarvis.Core.Settings;

namespace Jarvis.App.Pet;

/// <summary>
/// Spielt das Haustier auf dem Startbildschirm ab: fragt im Takt, welches Bild jetzt zu sehen ist, und zeigt es. Beim
/// Start folgt es seinem Auftritt, danach entscheidet das <see cref="PetBrain"/>. Die Bilder liegen im Ordner „pet“ der
/// Konsole; fehlt er oder ist etwas darin beschädigt, bleibt das Haustier weg und der Grund steht im Protokoll.
/// </summary>
public sealed class PetPlayer
{
    /// <summary>Reicht für die 64 Bilder der Sitz-Schleife mit ihren Karten (307 MB) und neun weitere; alle Folgen zusammen wären 11 GB.</summary>
    private const long CacheBytes = 352L * 1024 * 1024;
    /// <summary>So viele Bilder werden vorab dekodiert: zwei Sekunden, falls die Festplatte gerade viel zu tun hat.</summary>
    private const int ReadAhead = 24;
    /// <summary>Ist das Haustier nicht zu sehen, reicht ein Blick je Sekunde, ob es zurückkommt.</summary>
    private static readonly TimeSpan AwayInterval = TimeSpan.FromSeconds(1);

    private readonly ConsoleContext _context;
    private readonly MainWindow _window;
    /// <summary>Im Rang des Zeichnens: Mit dem üblichen Rang käme er nicht dran, solange sich im Zimmer ständig etwas bewegt.</summary>
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Render);
    private readonly PurrSound _purr;

    private PetBrain? _brain;
    private PetFrames? _frames;
    private PetManifest? _manifest;
    /// <summary>Der Auftritt beim Start; danach entscheidet das <see cref="PetBrain"/>.</summary>
    private PetOpening? _opening;
    /// <summary>Für diesen Start ist <see cref="_opening"/> berechnet; mit der geladenen Musik kommt ein neuer.</summary>
    private Opening? _openingStart;
    private TimeSpan _frameInterval;
    private bool _isAway;
    private bool _isPurring;
    /// <summary>Die ersten Bilder sind geladen, ab hier läuft der Takt.</summary>
    private bool _isPlaying;
    /// <summary>Der Takt ist das Zeichnen des Bildschirms und nicht <see cref="_timer"/>.</summary>
    private bool _isDrawing;
    private TimeSpan _lastDrawing;
    /// <summary>Zählt jedes Laden: Schaltet jemand schnell aus und an, verwirft das ältere Laden sein Ergebnis.</summary>
    private int _loads;

    public PetPlayer(ConsoleContext context, MainWindow window)
    {
        _context = context;
        _window = window;
        _purr = new PurrSound(context.Log, window);
        _timer.Tick += (_, _) => Tick();
        context.Input.AnyInput += () => _brain?.Input(DateTimeOffset.Now);
        window.ToastShown += visibleFor => _brain?.ToastShown(DateTimeOffset.Now, visibleFor);
    }

    /// <summary>Liest den Ordner neu ein: beim Start und nach dem Schalter in den Einstellungen.</summary>
    // Über den Dispatcher, damit nach jedem Warten wieder der UI-Thread dran ist, egal von wo der Aufruf kommt.
    public Task ReloadAsync() => _window.Dispatcher.InvokeAsync(LoadAsync).Task.Unwrap();

    /// <summary>Endet, sobald jedes Bild für den Auftritt beim Start im Speicher von Windows liegt oder niemand ihn mehr sehen will.</summary>
    public Task LoadOpeningAsync(CancellationToken skipped) =>
        _window.Dispatcher.InvokeAsync(() => PreloadOpeningAsync(skipped)).Task.Unwrap();

    private async Task PreloadOpeningAsync(CancellationToken skipped)
    {
        await _context.PetLoading;
        if (_manifest is not { } manifest) return;
        var frames = _frames;
        try
        {
            if (await Task.Run(() => manifest.Preload(PetOpening.FindFrames(manifest), skipped)) is { } damage) OnDamaged(frames, damage);
        }
        catch (OperationCanceledException)
        {
            // Übersprungen: Das Haustier sitzt schon auf dem Startbildschirm und lädt dort selbst, was es braucht.
        }
        // Bewusst jede Ausnahme, wie beim Laden: Kaputte Dateien nennt Preload. Was hier ankommt, ist ein Fehler im Code.
        catch (Exception ex)
        {
            OnDamaged(frames, ex.ToString());
        }
    }

    private async Task LoadAsync()
    {
        int load = ++_loads;
        Stop();
        if (!_context.Settings.Pet.IsEnabled) return;
        try
        {
            string folder = _context.Paths.PetDirectory, look = NameOfLook();
            var (manifest, problem) = await Task.Run(() =>
            {
                var loaded = PetManifest.TryLoad(folder, look, out string reason);
                return (loaded, reason);
            });
            if (load != _loads) return;
            if (manifest is null)
            {
                _context.Log.Write($"Haustier nicht geladen: {problem}");
                return;
            }

            var frames = SetUp(manifest);
            // Der erste Aufruf bestellt nur, was gleich zu sehen ist: Das Haustier erscheint nicht erst nach einem leeren Moment.
            _isAway = false;
            Tick();
            await frames.WhenIdle();
            if (load != _loads || _frames != frames) return;

            _context.Log.Write($"Haustier geladen: {manifest.Clips.Count} Folgen");
            _isPlaying = true;
            if (_brain is { CanBeStroked: true } brain) _context.StrokePet = () => brain.Stroke(DateTimeOffset.Now);
            SetPace(_frameInterval);
            Tick();
        }
        // Bewusst jede Ausnahme, wie beim Laden der Startmusik: Erwartbare Fehler fängt TryLoad selbst ab. Was hier ankommt,
        // ist ein Fehler im Code; er gehört ins Protokoll und darf die Konsole nicht beenden.
        catch (Exception ex)
        {
            if (load == _loads) GiveUp(ex.ToString());
        }
    }

    /// <summary>Unterordner mit den Bildern, die im Licht dieses Zimmers aufgenommen sind.</summary>
    private string NameOfLook() => _context.Settings.Display.Look == ConsoleLook.Light ? PetManifest.DayLook : PetManifest.EveningLook;

    private PetFrames SetUp(PetManifest manifest)
    {
        PetFrames? frames = null;
        frames = new PetFrames(manifest, CacheBytes,
            reason => _window.Dispatcher.BeginInvoke(() => OnDamaged(frames, reason)));
        _frames = frames;
        _manifest = manifest;
        _brain = new PetBrain(manifest, _context.Settings.Power, Random.Shared.NextDouble, DateTimeOffset.Now);
        _frameInterval = TimeSpan.FromSeconds(0.5 / manifest.Fps);
        _window.Pet.Place(manifest);
        return frames;
    }

    private void Tick()
    {
        if (_brain is not { } brain || _frames is not { } frames) return;
        try
        {
            var next = PlayOpening(brain);
            Purr(brain.IsPurring);
            // Der Auftritt kann einen Takt vor der Landung enden; bis dahin bleibt stehen, was zu sehen ist.
            if (next is null && _context.Input.Intro.IsActive) return;
            if ((next ?? LiveOn(brain)) is var (picture, upcoming))
            {
                _isAway = false;
                Show(frames, picture, upcoming);
                SetPace(_frameInterval);
                return;
            }
            if (!_isAway)
            {
                _isAway = true;
                _window.Pet.Hide();
                Purr(false);
                frames.Clear();
            }
            SetPace(AwayInterval);
        }
        // Bewusst jede Ausnahme: Der Takt läuft, solange die Konsole läuft. Ein Fehler hier würde sie beenden,
        // und der Wächter startete sie in einer Schleife neu.
        catch (Exception ex)
        {
            GiveUp(ex.ToString());
        }
    }

    /// <summary>
    /// Solange es sich zwischen zwei Bildern bewegen kann, kommt der nächste Takt mit jedem Zeichnen des Bildschirms,
    /// sonst nach <paramref name="interval"/>.
    /// </summary>
    private void SetPace(TimeSpan interval)
    {
        if (!_isPlaying) return;
        bool isDrawing = !_isAway && !_context.ReduceMotion && _window.Pet.IsSmooth;
        if (isDrawing != _isDrawing)
        {
            _isDrawing = isDrawing;
            if (isDrawing) CompositionTarget.Rendering += OnRendering;
            else CompositionTarget.Rendering -= OnRendering;
        }
        _timer.Interval = interval;
        _timer.IsEnabled = !isDrawing;
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        // WPF meldet dasselbe Zeichnen manchmal zweimal.
        var time = ((RenderingEventArgs)e).RenderingTime;
        if (time == _lastDrawing) return;
        _lastDrawing = time;
        Tick();
    }

    /// <summary>Der Auftritt endet mit seinem letzten Bild oder sobald nach der Landung etwas anderes auf dem Bildschirm steht.</summary>
    private (PetPicture Picture, IReadOnlyList<PetFrame> Upcoming)? PlayOpening(PetBrain brain)
    {
        if (_context.Opening is not { } start || _manifest is null) return null;
        if (_opening is null || _openingStart != start)
        {
            _openingStart = start;
            _opening = new PetOpening(_manifest, start.Score);
        }
        bool isOnStage = _context.Input.Intro.IsActive || Situation() is { IsHomeShown: true, IsConsoleInFront: true };
        if (isOnStage)
        {
            var time = start.ReadTime();
            // Sitzend erscheint es, wenn jemand überspringt; in der Endhaltung geht es nach dem Auftritt weiter.
            if (_opening.At(time) is { } picture) return (picture, [.. _opening.Upcoming(time, ReadAhead), new PetFrame(PetClips.Sit, 1), new PetFrame(_opening.EndPose, 1)]);
            brain.TakeOver(_opening.EndPose);
        }
        _context.Opening = null;
        _opening = null;
        _openingStart = null;
        return null;
    }

    private (PetPicture Picture, IReadOnlyList<PetFrame> Upcoming)? LiveOn(PetBrain brain)
    {
        if (brain.Advance(DateTimeOffset.Now, Situation()) is not { } picture) return null;
        // Ohne Bewegung (Vorschau) bleibt es beim ersten Bild der Sitz-Schleife, damit jedes Vorschaubild gleich aussieht.
        if (_context.ReduceMotion) picture = new PetPicture(new PetFrame(PetClips.Sit, 1), null, 1);
        return (picture, brain.Upcoming(ReadAhead));
    }

    private void Purr(bool isPurring)
    {
        isPurring &= _context.Sounds.Enabled;
        if (isPurring == _isPurring) return;
        _isPurring = isPurring;
        _purr.Set(isPurring);
        _context.HomeMusic.SoftenForPurring(isPurring);
    }

    private void Show(PetFrames frames, PetPicture picture, IReadOnlyList<PetFrame> upcoming)
    {
        _window.Pet.Show(picture, frames.TryGet);

        var wanted = new List<PetFrame> { picture.Frame };
        if (picture.Under is { } keep) wanted.Add(keep);
        if (picture.Next is { } next) wanted.Add(next);
        wanted.AddRange(upcoming);
        if (_manifest is { } manifest) wanted.AddRange([.. wanted.Select(manifest.FindBall).OfType<PetFrame>()]);
        frames.Prepare(wanted);
    }

    private PetSituation Situation() => new(
        IsHomeShown: _context.Navigator.CurrentPage is HomePage && !_context.Input.Intro.IsActive,
        IsConsoleInFront: _context.IsConsoleInFront(),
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
        CompositionTarget.Rendering -= OnRendering;
        _isPlaying = _isDrawing = false;
        _window.Pet.Hide();
        Purr(false);
        _context.StrokePet = null;
        _frames?.Dispose();
        _frames = null;
        _brain = null;
        _manifest = null;
        _opening = null;
        _openingStart = null;
    }
}
