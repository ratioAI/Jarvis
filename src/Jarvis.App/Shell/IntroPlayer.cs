using System;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using System.Windows.Media;
using Jarvis.App.Controls;
using Jarvis.App.Services;
using Jarvis.Core.Intro;

namespace Jarvis.App.Shell;

/// <summary>
/// Spielt das Intro beim Start über dem Startbildschirm, der darunter schon lädt. Die Zeitleiste folgt der Audioposition
/// der Startmusik; ohne Musik zählt die Systemuhr, damit das Intro auch stumm sein Ende erreicht.
/// </summary>
public sealed class IntroPlayer
{
    /// <summary>Länger soll niemand auf Schwarz warten, etwa weil die Datei auf einem schlafenden Laufwerk liegt.</summary>
    private static readonly TimeSpan MusicWaitLimit = TimeSpan.FromSeconds(2);
    /// <summary>
    /// So weit darf die Musikuhr hinter der echten Zeit zurückbleiben, etwa weil die Ausgabe immer wieder stockt. Danach
    /// endet das Intro nach der echten Zeit, denn bis zu seinem Ende schluckt es jede Eingabe.
    /// </summary>
    private static readonly TimeSpan MaxMusicClockLag = TimeSpan.FromSeconds(1);
    /// <summary>Die Systemzeilen ändern sich selten; sie nur so oft zu lesen, hält jeden Frame schlank.</summary>
    private static readonly TimeSpan StatusInterval = TimeSpan.FromMilliseconds(250);
    private const string DateFormat = "dddd, d. MMMM yyyy";
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");
    /// <summary>Bis die Musik bereit ist, steht nur der schwache Ring auf Schwarz; die Zahl der Einzähler-Striche kennt erst die Analyse.</summary>
    private static readonly IntroFrame Darkness = default;

    private readonly ConsoleContext _context;
    private readonly MainWindow _window;
    private readonly IntroView _view;
    private readonly Stopwatch _sinceBegin = Stopwatch.StartNew();
    private ClockedTimeline? _timeline;
    private StartMusic? _music;
    private bool _isMusicCancelled;
    private volatile bool _isNetworkUp;
    private TimeSpan _statusReadAt;

    private IntroPlayer(ConsoleContext context, MainWindow window)
    {
        _context = context;
        _window = window;
        _view = new IntroView(context.ReduceMotion);
    }

    /// <summary>Muss vor dem ersten Zeigen des Fensters kommen, damit der Startbildschirm nie ohne Intro aufblitzt.</summary>
    public static void Play(ConsoleContext context, MainWindow window) => new IntroPlayer(context, window).Begin();

    private void Begin()
    {
        var settings = _context.Settings.Intro;
        var now = DateTime.Now;
        _view.SetGreeting(Greeting.Compose(now, settings.GreetingName), now.ToString(DateFormat, German));
        _isNetworkUp = IsNetworkAvailable();
        NetworkChange.NetworkAvailabilityChanged += OnNetworkAvailabilityChanged;
        ShowStatus();
        _view.Render(Darkness);
        _window.ShowIntro(_view);

        var gate = _context.Input.Intro;
        gate.SkipRequested += OnSkipRequested;
        gate.Begin();
        _context.FadeOutStartMusic = FadeOutMusic;
        _window.Closed += (_, _) => ReleaseMusic();
        CompositionTarget.Rendering += OnRendering;
        _ = LoadMusicAsync(settings.MusicPath, settings.MusicVolumePercent);
    }

    /// <summary>Analyse und Gerät brauchen bis zu einigen hundert Millisekunden; das Bild bleibt dabei flüssig schwarz.</summary>
    private async Task LoadMusicAsync(string? path, int volumePercent)
    {
        StartMusic? music;
        try
        {
            music = await Task.Run(() => StartMusic.TryOpen(path, volumePercent, _context.Log));
        }
        catch (Exception ex)
        {
            // Erwartbare Fehler fängt TryOpen selbst ab; was hier ankommt, ist ein Fehler im Code. Er gehört ins Protokoll,
            // soll aber nicht den Start der Konsole kosten, deshalb läuft das Intro dann stumm.
            _context.Log.Write($"Startmusik nicht geladen: {ex}");
            music = null;
        }
        OnMusicLoaded(music);
    }

    /// <summary>Kommt die Musik erst nach dem Start der Zeitleiste, spielt sie nur noch für den Startbildschirm.</summary>
    private void OnMusicLoaded(StartMusic? music)
    {
        if (music is null)
        {
            if (_timeline is null) StartSilentTimeline();
            return;
        }
        if (_isMusicCancelled)
        {
            music.Dispose();
            return;
        }
        _music = music;
        if (_timeline is null) StartTimeline(music.Cues, () => music.Position);
        music.Play();
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        if (_timeline is null)
        {
            if (_sinceBegin.Elapsed < MusicWaitLimit) return;
            StartSilentTimeline();
        }
        RefreshStatus();
        var frame = _timeline.ReadFrame();
        _view.Render(frame);
        if (frame.Exit > 0) _window.RevealStageUnderIntro();
        if (frame.IsFinished) Finish();
    }

    /// <summary>Vor dem Laden der Musik gibt es noch keine Zeitleiste; das Intro endet dann stumm, und die Musik kommt nach.</summary>
    private void OnSkipRequested()
    {
        if (_timeline is null) StartSilentTimeline();
        _timeline.Skip();
    }

    private void Finish()
    {
        CompositionTarget.Rendering -= OnRendering;
        NetworkChange.NetworkAvailabilityChanged -= OnNetworkAvailabilityChanged;
        var gate = _context.Input.Intro;
        gate.SkipRequested -= OnSkipRequested;
        gate.Finish();
        _window.HideIntro();
    }

    [MemberNotNull(nameof(_timeline))]
    private void StartSilentTimeline()
    {
        var silence = Stopwatch.StartNew();
        StartTimeline(cues: null, () => silence.Elapsed);
    }

    [MemberNotNull(nameof(_timeline))]
    private void StartTimeline(MusicCues? cues, Func<TimeSpan> clock) =>
        _timeline = new ClockedTimeline(new IntroTimeline(cues, _context.ReduceMotion), clock);

    /// <summary>Vor dem Laden gilt das Ausblenden auch für Musik, die erst noch kommt.</summary>
    private void FadeOutMusic()
    {
        _isMusicCancelled = true;
        _music?.FadeOut();
    }

    private void ReleaseMusic()
    {
        _isMusicCancelled = true;
        _music?.Dispose();
    }

    private void RefreshStatus()
    {
        if (_sinceBegin.Elapsed - _statusReadAt >= StatusInterval) ShowStatus();
    }

    /// <summary>Solange der erste Scan läuft, meldet die Bibliothek „wird geladen“ statt einer falschen Null.</summary>
    private void ShowStatus()
    {
        _statusReadAt = _sinceBegin.Elapsed;
        var library = _context.Library;
        _view.SetStatus(IntroStatus.DescribeLines(_context.Pads.Pads.Count, library.HasScanned ? library.Games.Count : null,
            _context.Vpn.Current, _isNetworkUp, _context.Updates.CurrentVersion.ToString()));
    }

    /// <summary>Kommt aus einem Thread des Netzwerkdienstes; der nächste Frame liest den Wert.</summary>
    private void OnNetworkAvailabilityChanged(object? sender, NetworkAvailabilityEventArgs e) => _isNetworkUp = e.IsAvailable;

    private static bool IsNetworkAvailable()
    {
        try
        {
            return NetworkInterface.GetIsNetworkAvailable();
        }
        catch (NetworkInformationException)
        {
            // Ohne lesbare Netzwerkliste kann die Konsole kein Netz nutzen, deshalb meldet die Zeile es als getrennt.
            return false;
        }
    }

    /// <summary>
    /// Die Zeitleiste mit der Uhr, der sie folgt, damit Zeichnen und Überspringen dieselbe Zeit lesen. Die echte Zeit
    /// begrenzt beide: Auch ein Überspringen auf einer hängenden Uhr endet spätestens kurz danach.
    /// </summary>
    private sealed class ClockedTimeline(IntroTimeline timeline, Func<TimeSpan> clock)
    {
        private readonly Stopwatch _sinceStart = Stopwatch.StartNew();

        public IntroFrame ReadFrame() =>
            timeline.ComputeFrame(_sinceStart.Elapsed > timeline.End + MaxMusicClockLag ? timeline.End : clock());

        public void Skip() => timeline.SkipAt(clock());
    }
}
