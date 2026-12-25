using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Jarvis.Core.Diagnostics;
using Jarvis.Core.Intro;
using Jarvis.Core.Sound;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace Jarvis.App.Services;

/// <summary>
/// Spielt das Schnurren des Haustiers, solange es verlangt ist, und blendet es weich ein und aus. Es hat eine eigene
/// Ausgabe, damit kein Tastenklang es abschneidet, und gibt das Gerät danach wieder frei. Läuft auf dem UI-Thread.
/// </summary>
public sealed class PurrSound
{
    private const int OutputLatencyMilliseconds = 100;
    private static readonly TimeSpan FadeIn = TimeSpan.FromSeconds(0.7);
    private static readonly TimeSpan FadeOut = TimeSpan.FromSeconds(1.8);

    private readonly FileLog _log;
    private readonly DispatcherTimer _release = new() { Interval = FadeOut + TimeSpan.FromMilliseconds(2 * OutputLatencyMilliseconds) };
    private Playback? _playback;
    private bool _isPurring;
    private bool _isOpening;

    public PurrSound(FileLog log, Window window)
    {
        _log = log;
        _release.Tick += (_, _) => Release();
        window.Closed += (_, _) =>
        {
            _isPurring = false;
            Release();
        };
    }

    public void Set(bool isPurring)
    {
        _isPurring = isPurring;
        if (!isPurring)
        {
            _playback?.Ramp.MoveTo(0, FadeOut);
            _release.Start();
            return;
        }
        _release.Stop();
        if (_playback is { } playback) playback.Ramp.MoveTo(1, FadeIn);
        else if (!_isOpening) _ = OpenAsync();
    }

    private async Task OpenAsync()
    {
        _isOpening = true;
        try
        {
            // Das Gerät zu öffnen dauert manchmal eine Zehntelsekunde; so lange stünde sonst das Bild.
            var playback = await Task.Run(() => new Playback());
            _playback = playback;
            // Bis das Gerät offen war, kann es schon genug haben oder das Fenster geschlossen sein.
            if (!_isPurring)
            {
                Release();
                return;
            }
            playback.Output.PlaybackStopped += (_, e) => OnStopped(playback, e.Exception);
            playback.Ramp.MoveTo(1, FadeIn);
            playback.Output.Play();
        }
        // Bewusst jede Ausnahme, wie bei der Musik auf dem Startbildschirm: Ohne Tongerät schnurrt es eben still.
        catch (Exception ex)
        {
            _log.Write($"Schnurren nicht abgespielt: {ex.Message}");
            Release();
        }
        finally
        {
            _isOpening = false;
        }
    }

    private void OnStopped(Playback playback, Exception? error)
    {
        if (playback != _playback) return;
        if (error is not null) _log.Write($"Schnurren abgebrochen: {error.Message}");
        Release();
    }

    private void Release()
    {
        _release.Stop();
        var playback = _playback;
        _playback = null;
        playback?.Output.Dispose();
    }

    private sealed class Playback
    {
        private static readonly Lazy<float[]> Purr = new(PurrSynth.Render);

        public Playback()
        {
            var loop = new Loop(Purr.Value, Ramp);
            Output = new WasapiOut(AudioClientShareMode.Shared, OutputLatencyMilliseconds);
            Output.Init(new MonoToStereoSampleProvider(loop).ToWaveProvider());
        }

        public VolumeRamp Ramp { get; } = new(PurrSynth.SampleRate, channels: 1, level: 0);
        public WasapiOut Output { get; }
    }

    /// <summary>Spielt dieselben Werte immer wieder von vorn.</summary>
    private sealed class Loop(float[] samples, VolumeRamp ramp) : ISampleProvider
    {
        private int _position;

        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(PurrSynth.SampleRate, 1);

        public int Read(float[] buffer, int offset, int count)
        {
            for (int i = 0; i < count; i++)
            {
                buffer[offset + i] = samples[_position];
                _position = (_position + 1) % samples.Length;
            }
            ramp.Apply(buffer.AsSpan(offset, count));
            return count;
        }
    }
}
