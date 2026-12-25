using System;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using Jarvis.App.Controls;
using Jarvis.App.Services;
using Jarvis.Core.Intro;
using Jarvis.Core.Settings;

namespace Jarvis.App.Shell;

/// <summary>
/// Spielt den Start zur Startmusik: zeigt das dunkle Zimmer, bis alles geladen ist, führt die Lichter dann nach der Stelle im
/// Lied und lässt es am Ende leiser werden; dann übernimmt es <see cref="HomeMusic"/>. Ohne Musik zählt die Systemuhr.
/// </summary>
public sealed class IntroPlayer
{
    /// <summary>Danach öffnet sich der Vorhang auch ohne Haustier: Das dunkle Zimmer zeigt, dass die Konsole läuft.</summary>
    private static readonly TimeSpan CurtainLimit = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan CurtainRaise = TimeSpan.FromSeconds(1.3);
    /// <summary>
    /// So weit darf die Musikuhr hinter der echten Zeit zurückbleiben, etwa weil die Ausgabe immer wieder stockt. Danach
    /// zählt die echte Zeit, denn bis zur Landung kommt keine Eingabe durch.
    /// </summary>
    private static readonly TimeSpan MaxMusicClockLag = TimeSpan.FromSeconds(1);

    private static readonly TimeSpan MusicEnding = TimeSpan.FromSeconds(7);
    private static readonly TimeSpan FadeWhenSkipped = TimeSpan.FromMilliseconds(600);
    private static readonly TimeSpan FadeForOtherSound = TimeSpan.FromSeconds(1.5);

    private readonly ConsoleContext _context;
    private readonly MainWindow _window;
    private readonly IntroStage _stage;
    private readonly Stopwatch _sinceBegin = Stopwatch.StartNew();
    private readonly Stopwatch _sinceCurtain = new();
    private readonly Stopwatch _sinceStart = new();
    /// <summary>Bricht das Laden für den Auftritt ab; die Festplatte ist dann frei für den Startbildschirm.</summary>
    private readonly CancellationTokenSource _skipped = new();
    /// <summary>Jede Partitur beginnt im Dunkeln, das Bild dafür ist immer gleich.</summary>
    private readonly IntroFrame _darkness = new IntroTimeline(IntroScore.From(null)).ComputeFrame(TimeSpan.Zero);
    private Func<TimeSpan> _readMusicTime = () => TimeSpan.Zero;
    private TimeSpan _startTime;
    private IntroTimeline? _timeline;
    private StartMusic? _music;
    /// <summary>Lied, Lichter und Haustier sind bereit, oder es steht fest, was davon fehlt.</summary>
    private bool _isLoaded;
    private bool _isMusicOver;
    private bool _hasHandedOver;
    private bool _isSkipped;
    private bool _hasLanded;
    private bool _hasLeft;

    private IntroPlayer(ConsoleContext context, MainWindow window)
    {
        _context = context;
        _window = window;
        _stage = new IntroStage(window);
        window.Closed += (_, _) => ReleaseMusic();
    }

    /// <summary>Muss vor dem ersten Zeigen des Fensters kommen, damit der Startbildschirm nie ohne Intro aufblitzt.</summary>
    public static void Play(ConsoleContext context, MainWindow window) => new IntroPlayer(context, window).Begin();

    private void Begin()
    {
        var settings = _context.Settings.Intro;
        ShowDarkRoom();
        // Wann es aufwacht, steht erst mit der Musik fest; bis dahin schläft das Haustier.
        _context.Opening = new Opening(IntroScore.From(null), () => _sinceCurtain.Elapsed);

        _context.Input.Intro.SkipRequested += OnSkipRequested;
        _context.Input.Intro.Begin();
        _context.FadeOutStartMusic = () => SilenceMusic(FadeForOtherSound);
        CompositionTarget.Rendering += OnRendering;
        // Über den Dispatcher, damit nach dem Laden wieder der UI-Thread dran ist, egal von wo der Aufruf kommt.
        _window.Dispatcher.InvokeAsync(() => LoadAllAsync(settings));
    }

    private async Task LoadAllAsync(IntroSettings settings)
    {
        await Task.WhenAll(
            PrepareRoomAsync(),
            LoadMusicAsync(settings.MusicPath, settings.MusicVolumePercent),
            _context.LoadPetOpening(_skipped.Token));
        if (_isSkipped) return;
        _isLoaded = true;
        _context.Log.Write($"Start geladen nach {_sinceBegin.Elapsed.TotalSeconds:0.0} s");
    }

    /// <summary>Der Vorhang geht auf, sobald die Lichter geladen sind und das Haustier an seinem Platz liegt.</summary>
    private async Task PrepareRoomAsync()
    {
        var petOrLimit = Task.WhenAny(_context.PetLoading, Task.Delay(CurtainLimit));
        var images = await LoadAsync("Lichter", RoomLights.LoadImages);
        // Wer sofort überspringt, ist schon auf dem Startbildschirm; die Lichter deckten ihn sonst dauerhaft zu.
        if (_hasLeft) return;
        if (images is not null) _stage.SetLights(images);
        await petOrLimit;
        _sinceCurtain.Start();
    }

    /// <summary>Analyse und Gerät brauchen bis zu einigen hundert Millisekunden; das Bild bleibt dabei flüssig.</summary>
    private async Task LoadMusicAsync(string? path, int volumePercent)
    {
        var music = await LoadAsync("Startmusik", () => StartMusic.TryOpen(path, volumePercent, _context.Log));
        if (music is null) return;
        if (_timeline is null && !_isMusicOver)
        {
            _music = music;
            return;
        }
        // Zu spät: Der Start läuft schon ohne sie, und mitten hinein passte kein Anschlag mehr zum Bild.
        if (!_isMusicOver) _context.Log.Write("Startmusik kam zu spät, der Start läuft stumm");
        music.Dispose();
    }

    /// <summary>
    /// Erwartbare Fehler fangen die Lader selbst ab. Was hier ankommt, ist ein Fehler im Code; er gehört ins Protokoll, soll
    /// aber nicht den Start der Konsole kosten.
    /// </summary>
    private async Task<T?> LoadAsync<T>(string what, Func<T?> load) where T : class
    {
        try
        {
            return await Task.Run(load);
        }
        catch (Exception ex)
        {
            _context.Log.Write($"{what} nicht geladen: {ex}");
            return null;
        }
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        if (_timeline is null)
        {
            if (!IntroStartRule.ShouldBegin(_sinceBegin.Elapsed, _sinceCurtain.Elapsed, _isLoaded))
            {
                ShowDarkRoom();
                return;
            }
            Start();
        }
        var time = ReadTime();
        var frame = _timeline.ComputeFrame(time);
        _stage.Render(frame);
        if (!_hasLanded && _timeline.HasLandedAt(time)) Land();
        if (time.TotalSeconds >= _timeline.Score.Finale) HandOverMusic(MusicEnding);
        if (frame.IsFinished && frame.SinceTakeoff >= HomeEntrance.LengthSeconds) Finish();
    }

    private void ShowDarkRoom() =>
        _stage.Render(_darkness with { Curtain = 1 - Ease.InOut(_sinceCurtain.Elapsed / CurtainRaise) });

    private void OnSkipRequested()
    {
        bool isDark = _timeline is null;
        if (_timeline is null) StartSilently();
        // Aus dem Dunkeln muss sich kein Vorhang erst schließen, der Startbildschirm kommt dann sofort.
        if (!_timeline.SkipAt(isDark ? ReadTime() - IntroTimeline.CurtainClose : ReadTime())) return;
        _isSkipped = true;
        _skipped.Cancel();
        // Im Dunkeln hat das Lied noch nicht begonnen; dann fängt es auf dem Startbildschirm von selbst leise an.
        if (isDark) ReleaseMusic();
        HandOverMusic(FadeWhenSkipped);
    }

    private void Land()
    {
        _hasLanded = true;
        // Wer überspringt, will den fertigen Startbildschirm sehen, und dort sitzt das Haustier schon.
        if (_isSkipped) _context.Opening = null;
        _context.Input.Intro.SkipRequested -= OnSkipRequested;
        _context.Input.Intro.Finish();
        _stage.Land();
    }

    private void Finish()
    {
        CompositionTarget.Rendering -= OnRendering;
        _hasLeft = true;
        _stage.Leave();
    }

    [MemberNotNull(nameof(_timeline))]
    private void Start()
    {
        if (_music is not { } music)
        {
            StartSilently();
            return;
        }
        Start(music.Cues, music.Cues.Start, () => music.Position);
        _context.Log.Write($"Startmusik: {music.Cues.Strikes.Count} Anschläge erkannt, großer Einsatz bei {_timeline.Score.Ignition:0.0} s, Ausklang ab {_timeline.Score.Finale:0.0} s");
        music.Play();
    }

    [MemberNotNull(nameof(_timeline))]
    private void StartSilently() => Start(cues: null, TimeSpan.Zero, () => _sinceStart.Elapsed);

    [MemberNotNull(nameof(_timeline))]
    private void Start(MusicCues? cues, TimeSpan startTime, Func<TimeSpan> readMusicTime)
    {
        _timeline = new IntroTimeline(IntroScore.From(cues));
        _startTime = startTime;
        _readMusicTime = readMusicTime;
        _sinceStart.Start();
        _context.Opening = new Opening(_timeline.Score, ReadTime);
    }

    private TimeSpan ReadTime()
    {
        var music = _readMusicTime();
        var latest = _startTime + _sinceStart.Elapsed - MaxMusicClockLag;
        return music > latest ? music : latest;
    }

    /// <summary>Der Auftritt der Musik ist vorbei; ab hier läuft sie leise weiter oder klingt aus. Nur der erste Aufruf zählt.</summary>
    private void HandOverMusic(TimeSpan length)
    {
        if (_hasHandedOver) return;
        _hasHandedOver = _isMusicOver = true;
        _context.FadeOutStartMusic = _context.HomeMusic.MakeRoom;
        _context.HomeMusic.TakeOver(_music, length);
        _music = null;
    }

    /// <summary>Vor dem Laden gilt das Ausblenden auch für Musik, die erst noch kommt.</summary>
    private void SilenceMusic(TimeSpan length)
    {
        _isMusicOver = true;
        _music?.FadeOut(length);
    }

    private void ReleaseMusic()
    {
        _isMusicOver = true;
        _music?.Dispose();
        _music = null;
    }
}
