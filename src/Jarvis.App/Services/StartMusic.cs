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
/// Anfangs die Wiedergabe nicht vorspult; die beginnt erst kurz vor dem ersten Ton. Nach dem Start läuft sie auf Wunsch leise
/// weiter und beginnt am Ende des Lieds von vorn. Abspielen, Position und Lautstärke dürfen aus jedem Thread kommen.
/// </summary>
public sealed class StartMusic : IDisposable
{
    /// <summary>Kurz genug, dass Bild und Ton beieinander bleiben, lang genug gegen Aussetzer auf einem beschäftigten PC.</summary>
    private const int OutputLatencyMilliseconds = 100;
    private const int FullPercent = 100;
    /// <summary>Die Analyse liest in kleinen Stücken, damit sie nach dem Analysefenster aufhört und nicht die ganze Datei dekodiert.</summary>
    private const int AnalysisChunkFrames = 4096;
    /// <summary>
    /// Das Ausblenden zählt dort, wo die Ausgabe liest, hörbar wird es erst eine Pufferlänge später. Ohne diese Zugabe
    /// bräche das Freigeben das letzte gepufferte Stück ab, und das Ende knackte.
    /// </summary>
    private static readonly TimeSpan ReleaseDelay = TimeSpan.FromMilliseconds(OutputLatencyMilliseconds);

    private readonly object _lock = new();
    private readonly MediaFoundationReader _reader;
    /// <summary>Die Lautstärke aus den Einstellungen.</summary>
    private readonly SampleChannel _volume;
    private readonly SongLoop _loop;
    private readonly VolumeRamp _ramp;
    private readonly WasapiOut _output;
    private readonly FileLog _log;
    private readonly IntroClock _clock = new(TimeProvider.System);
    private Timer? _releaseTimer;
    private volatile bool _hasStopped;
    /// <summary>Dann ist sie ganz ausgeblendet; null, solange sie weiterspielen soll.</summary>
    private long? _silentAt;
    private bool _isReleased;

    private StartMusic(MediaFoundationReader reader, MusicCues cues, TimeSpan skipped, double level, int volumePercent, FileLog log)
    {
        _reader = reader;
        _volume = new SampleChannel(reader) { Volume = ToVolume(volumePercent) };
        _loop = new SongLoop(_volume, reader);
        _ramp = new VolumeRamp(_volume.WaveFormat.SampleRate, _volume.WaveFormat.Channels, level);
        _output = new WasapiOut(AudioClientShareMode.Shared, OutputLatencyMilliseconds);
        _output.Init(new RampedSamples(new OffsetSampleProvider(_loop) { SkipOver = skipped }, _ramp).ToWaveProvider());
        _log = log;
        Cues = cues;
        _output.PlaybackStopped += OnPlaybackStopped;
    }

    /// <summary>Anschläge und großer Einsatz aus den ersten Sekunden der Datei.</summary>
    public MusicCues Cues { get; }

    /// <summary>
    /// Stelle im Lied, an der auch das Intro steht: was gerade aus dem Lautsprecher kommt, nicht wie weit die Datei gelesen
    /// ist. Endet, hängt oder verklingt die Musik, zählt die Systemuhr ab dort weiter, damit das Intro trotzdem sein Ende
    /// erreicht.
    /// </summary>
    public TimeSpan Position
    {
        get
        {
            lock (_lock) ReadAudioPosition();
            return Cues.Start + _clock.Elapsed;
        }
    }

    /// <summary>So weit ist die Datei gelesen; hier lässt sich das Lied mit <see cref="TryReopen"/> fortsetzen.</summary>
    public TimeSpan FilePosition
    {
        get
        {
            lock (_lock) return _isReleased ? TimeSpan.Zero : _reader.CurrentTime;
        }
    }

    /// <summary>Sie klingt aus oder ist schon zu Ende, auch durch einen Gerätefehler.</summary>
    public bool IsEnding
    {
        get
        {
            lock (_lock) return _isReleased || _hasStopped || _silentAt is not null;
        }
    }

    /// <summary>
    /// Öffnet das Lied für den Start und wartet dafür auf das Ausgabegerät. Jeder erwartbare Fehler ergibt null, weil das Intro
    /// dann still läuft, statt den Start der Konsole zu kosten.
    /// </summary>
    public static StartMusic? TryOpen(string? path, int volumePercent, FileLog log) =>
        StartMusicFile.TryOpen(path, file =>
        {
            StartMusicFile.WaitForOutput(HasOutput, Thread.Sleep);
            return Open(file, volumePercent, log);
        }, log);

    /// <summary>
    /// Öffnet das Lied noch einmal an der Stelle <paramref name="at"/> und still; hörbar wird es mit <see cref="SettleTo"/>.
    /// Fehler ergeben null wie bei <see cref="TryOpen"/>.
    /// </summary>
    public static StartMusic? TryReopen(string? path, int volumePercent, TimeSpan at, FileLog log) =>
        StartMusicFile.TryOpen(path, file => Reopen(file, volumePercent, at, log), log);

    /// <summary>Nach dem Ausblenden bleibt es still, auch wenn das Intro erst danach starten will.</summary>
    public void Play()
    {
        lock (_lock)
        {
            if (_isReleased || _silentAt is not null) return;
            _output.Play();
        }
    }

    public void SetVolume(int percent) => _volume.Volume = ToVolume(percent);

    /// <summary>
    /// Bringt die Musik in <paramref name="length"/> auf einen Teil ihrer Lautstärke und lässt sie dort weiterlaufen, am Ende
    /// des Lieds wieder von vorn. Wer schon ausklingt, bleibt dabei.
    /// </summary>
    public void SettleTo(double level, TimeSpan length)
    {
        lock (_lock)
        {
            if (_isReleased || _silentAt is not null) return;
            _loop.IsEnabled = true;
            _ramp.MoveTo(level, length);
        }
    }

    /// <summary>
    /// Blendet aus und gibt danach Gerät und Datei frei, weil die Konsole sie sonst bis zum Beenden hielte. Klingt die Musik
    /// schon aus, zählt der Aufruf nur, wenn es damit schneller geht.
    /// </summary>
    public void FadeOut(TimeSpan length)
    {
        lock (_lock)
        {
            long silentAt = Environment.TickCount64 + (long)length.TotalMilliseconds;
            if (_isReleased || _silentAt <= silentAt) return;
            _silentAt = silentAt;
            DetachClockFromAudio();
            _ramp.MoveTo(0, length);
            _releaseTimer ??= new Timer(_ => Dispose());
            _releaseTimer.Change(length + ReleaseDelay, Timeout.InfiniteTimeSpan);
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
        return Create(reader, () => new StartMusic(reader, cues, skipped: cues.Start, level: 1, volumePercent, log));
    }

    private static StartMusic Reopen(string path, int volumePercent, TimeSpan at, FileLog log)
    {
        var reader = new MediaFoundationReader(path);
        return Create(reader, () =>
        {
            reader.CurrentTime = at < reader.TotalTime ? at : TimeSpan.Zero;
            return new StartMusic(reader, MusicCues.None, skipped: TimeSpan.Zero, level: 0, volumePercent, log);
        });
    }

    private static StartMusic Create(MediaFoundationReader reader, Func<StartMusic> create)
    {
        bool isReady = false;
        try
        {
            var music = create();
            isReady = true;
            return music;
        }
        finally
        {
            if (!isReady) reader.Dispose();
        }
    }

    private static bool HasOutput()
    {
        using var devices = new MMDeviceEnumerator();
        return devices.HasDefaultAudioEndpoint(DataFlow.Render, Role.Console);
    }

    private static float ToVolume(int percent) => Math.Clamp(percent, 0, FullPercent) / (float)FullPercent;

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
        !_isReleased && _silentAt is null && !_hasStopped && _output.PlaybackState == PlaybackState.Playing;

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

    /// <summary>Beginnt am Ende des Lieds von vorn, sobald es eingeschaltet ist.</summary>
    private sealed class SongLoop(ISampleProvider song, MediaFoundationReader reader) : ISampleProvider
    {
        private volatile bool _isEnabled;

        public bool IsEnabled { set => _isEnabled = value; }
        public WaveFormat WaveFormat => song.WaveFormat;

        public int Read(float[] buffer, int offset, int count)
        {
            int filled = 0;
            bool hasRewound = false;
            // Immer ganz füllen: Ein zu kurzes Stück gilt der nächsten Stufe schon als Ende des Lieds.
            while (filled < count)
            {
                int read = song.Read(buffer, offset + filled, count - filled);
                filled += read;
                if (read == 0)
                {
                    if (!_isEnabled || hasRewound) break;
                    reader.CurrentTime = TimeSpan.Zero;
                }
                hasRewound = read == 0;
            }
            return filled;
        }
    }

    private sealed class RampedSamples(ISampleProvider source, VolumeRamp ramp) : ISampleProvider
    {
        public WaveFormat WaveFormat => source.WaveFormat;

        public int Read(float[] buffer, int offset, int count)
        {
            int read = source.Read(buffer, offset, count);
            ramp.Apply(buffer.AsSpan(offset, read));
            return read;
        }
    }
}
