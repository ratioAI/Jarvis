using System;
using System.Runtime.InteropServices;
using System.Threading;
using Jarvis.Core.Diagnostics;
using Jarvis.Core.Intro;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace Jarvis.App.Services;

/// <summary>
/// Spielt die Startmusik des Intros und kennt ihre Einsätze. Die Datei wird zweimal geöffnet, damit die Analyse des
/// Anfangs die Wiedergabe nicht vorspult. Abspielen, Position und Ausblenden dürfen aus jedem Thread kommen.
/// </summary>
public sealed class StartMusic : IDisposable
{
    /// <summary>Kurz genug, dass Bild und Ton beieinander bleiben, lang genug gegen Aussetzer auf einem beschäftigten PC.</summary>
    private const int OutputLatencyMs = 100;
    private const int FullPercent = 100;
    /// <summary>Die Analyse liest in kleinen Stücken, damit sie nach dem Analysefenster aufhört und nicht die ganze Datei dekodiert.</summary>
    private const int AnalysisChunkFrames = 4096;
    private static readonly TimeSpan FadeOutLength = TimeSpan.FromSeconds(1.5);
    /// <summary>
    /// Das Ausblenden zählt dort, wo die Ausgabe liest, hörbar wird es erst eine Pufferlänge später. Ohne diese Zugabe
    /// bräche das Freigeben das letzte gepufferte Stück ab, und das Ende knackte.
    /// </summary>
    private static readonly TimeSpan ReleaseDelay = FadeOutLength + TimeSpan.FromMilliseconds(OutputLatencyMs);

    private readonly object _lock = new();
    private readonly MediaFoundationReader _reader;
    private readonly FadeInOutSampleProvider _fade;
    private readonly WasapiOut _output;
    private readonly FileLog _log;
    private readonly IntroClock _clock = new(TimeProvider.System);
    private Timer? _releaseTimer;
    private volatile bool _hasStopped;
    private bool _isReleased;

    private StartMusic(MediaFoundationReader reader, FadeInOutSampleProvider fade, WasapiOut output, MusicCues cues, FileLog log)
    {
        _reader = reader;
        _fade = fade;
        _output = output;
        _log = log;
        Cues = cues;
        _output.PlaybackStopped += OnPlaybackStopped;
    }

    /// <summary>Einzähler und erster Einsatz aus den ersten Sekunden der Datei.</summary>
    public MusicCues Cues { get; }

    /// <summary>Läuft die Musik noch? Nach dem Ende des Liedes, einem Gerätefehler oder dem Ausblenden nicht mehr.</summary>
    public bool IsPlaying
    {
        get
        {
            lock (_lock) return IsOutputPlaying();
        }
    }

    /// <summary>
    /// Uhr des Intros, die nie stehen bleibt: Solange die Musik spielt, zählt, was gerade aus dem Lautsprecher kommt, nicht
    /// wie weit die Datei gelesen ist. Ab Liedende, Gerätefehler, hängender Ausgabe, Ausblenden oder Freigeben zählt die
    /// Systemuhr ab der letzten Audioposition weiter, damit das Intro sein Ende auch ohne Musik erreicht.
    /// </summary>
    public TimeSpan Position
    {
        get
        {
            lock (_lock) ReadAudioPosition();
            return _clock.Elapsed;
        }
    }

    /// <summary>Liest den Anfang der Datei, erkennt die Einsätze und bereitet die Wiedergabe vor; jeder erwartbare Fehler ergibt null.</summary>
    public static StartMusic? TryOpen(string? path, int volumePercent, FileLog log) =>
        StartMusicFile.TryOpen(path, file => Open(file, volumePercent, log), log);

    /// <summary>Nach dem Ausblenden bleibt es still, auch wenn das Intro erst danach starten will.</summary>
    public void Play()
    {
        lock (_lock)
        {
            if (_isReleased || _releaseTimer is not null) return;
            _output.Play();
        }
    }

    /// <summary>Blendet weich aus und gibt danach Gerät und Datei frei; jeder weitere Aufruf ändert nichts.</summary>
    public void FadeOut()
    {
        lock (_lock)
        {
            if (_isReleased || _releaseTimer is not null) return;
            DetachClockFromAudio();
            _fade.BeginFadeOut(FadeOutLength.TotalMilliseconds);
            _releaseTimer = new Timer(_ => Dispose(), null, ReleaseDelay, Timeout.InfiniteTimeSpan);
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_isReleased) return;
            DetachClockFromAudio();
            _isReleased = true;
            _releaseTimer?.Dispose();
            _output.Dispose();
            _reader.Dispose();
        }
    }

    /// <summary>Scheitert ein Schritt, werden Gerät und Datei freigegeben, bevor der Fehler ins Protokoll geht.</summary>
    private static StartMusic Open(string path, int volumePercent, FileLog log)
    {
        var cues = AnalyzeStart(path);
        var reader = new MediaFoundationReader(path);
        WasapiOut? output = null;
        bool isReady = false;
        try
        {
            var volume = new SampleChannel(reader) { Volume = Math.Clamp(volumePercent, 0, FullPercent) / (float)FullPercent };
            var fade = new FadeInOutSampleProvider(volume);
            output = new WasapiOut(AudioClientShareMode.Shared, OutputLatencyMs);
            output.Init(fade.ToWaveProvider());
            var music = new StartMusic(reader, fade, output, cues, log);
            isReady = true;
            return music;
        }
        finally
        {
            if (!isReady)
            {
                output?.Dispose();
                reader.Dispose();
            }
        }
    }

    /// <summary>Die Erkennung braucht einen Kanal; Einsätze kommen in allen Kanälen gleichzeitig, deshalb reicht der Mittelwert.</summary>
    private static MusicCues AnalyzeStart(string path)
    {
        using var reader = new MediaFoundationReader(path);
        var samples = new SampleChannel(reader);
        int channels = samples.WaveFormat.Channels;
        int sampleRate = samples.WaveFormat.SampleRate;
        var mono = new float[(int)(MusicCues.AnalysisWindow.Ticks * sampleRate / TimeSpan.TicksPerSecond)];
        var chunk = new float[AnalysisChunkFrames * channels];
        int filled = 0;
        while (filled < mono.Length)
        {
            int wanted = Math.Min(AnalysisChunkFrames, mono.Length - filled) * channels;
            int read = samples.Read(chunk, 0, wanted);
            if (read == 0) break;
            filled += MixToMono(chunk.AsSpan(0, read), channels, mono.AsSpan(filled));
        }
        return MusicCues.Analyze(mono.AsSpan(0, filled), sampleRate);
    }

    private static int MixToMono(ReadOnlySpan<float> interleaved, int channels, Span<float> mono)
    {
        int frames = interleaved.Length / channels;
        for (int frame = 0; frame < frames; frame++)
        {
            float sum = 0;
            for (int channel = 0; channel < channels; channel++) sum += interleaved[frame * channels + channel];
            mono[frame] = sum / channels;
        }
        return frames;
    }

    /// <summary>Nur unter der Sperre, weil das Freigeben die Ausgabe sonst mitten im Lesen schließen könnte.</summary>
    private bool IsOutputPlaying() =>
        !_isReleased && _releaseTimer is null && !_hasStopped && _output.PlaybackState == PlaybackState.Playing;

    /// <summary>Nur unter der Sperre; nach dem Umschalten der Uhr ändert ein Wert nichts mehr.</summary>
    private void ReadAudioPosition()
    {
        if (!IsOutputPlaying() || _clock.HasStalled || !TryReadPlayedTime(out var played)) return;
        _clock.TakeAudioPosition(played);
        // Eine hängende Ausgabe meldet selbst keinen Fehler; ohne diesen Eintrag bliebe die stumme Musik unerklärt.
        if (_clock.HasStalled) _log.Write("Startmusik hängt, das Intro läuft nach der Systemuhr weiter.");
    }

    /// <summary>Liest die Audioposition ein letztes Mal, damit die Uhr ohne Sprung auf die Systemuhr übergeht.</summary>
    private void DetachClockFromAudio()
    {
        ReadAudioPosition();
        _clock.SwitchToSystemClock();
    }

    /// <summary>Verschwindet das Gerät gerade, scheitert das Lesen; der Wiedergabe-Thread meldet das gleich selbst und beendet die Musik.</summary>
    private bool TryReadPlayedTime(out TimeSpan played)
    {
        try
        {
            played = TimeSpan.FromSeconds((double)_output.GetPosition() / _output.OutputWaveFormat.AverageBytesPerSecond);
            return true;
        }
        catch (COMException)
        {
            played = TimeSpan.Zero;
            return false;
        }
    }

    /// <summary>
    /// Läuft im Wiedergabe-Thread, auf den das Freigeben unter der Sperre wartet; deshalb wird erst danach im Thread-Pool
    /// freigegeben, und sofort schaltet nur die Uhr mit ihrer eigenen Sperre um. So enden auch ein fertig gespieltes Lied
    /// und ein Gerätefehler ohne liegengebliebene Datei, und das Intro läuft trotzdem weiter.
    /// </summary>
    private void OnPlaybackStopped(object? sender, StoppedEventArgs e)
    {
        _clock.SwitchToSystemClock();
        _hasStopped = true;
        if (e.Exception is { } error) _log.Write($"Startmusik abgebrochen: {error.Message}");
        ThreadPool.QueueUserWorkItem(_ => Dispose());
    }
}
