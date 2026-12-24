namespace Jarvis.Core.Intro;

/// <summary>
/// Lautstärke, die gleichmäßig auf einen neuen Wert läuft. Ein neues Ziel gilt immer ab dem Wert, bei dem sie gerade ist:
/// So lässt sich ein langes Ausklingen abkürzen oder umkehren, ohne dass die Musik springt. Darf aus jedem Thread kommen.
/// </summary>
public sealed class VolumeRamp
{
    private readonly object _lock = new();
    private readonly int _sampleRate;
    private readonly int _channels;
    private double _level;
    private double _target;
    /// <summary>Um so viel ändert sich die Lautstärke von einem Augenblick zum nächsten.</summary>
    private double _step;

    public VolumeRamp(int sampleRate, int channels, double level = 1)
    {
        _sampleRate = sampleRate;
        _channels = channels;
        _level = _target = level;
    }

    /// <param name="target">0 ist still, 1 so laut wie die Datei.</param>
    public void MoveTo(double target, TimeSpan length)
    {
        lock (_lock)
        {
            _target = target;
            double moments = length.TotalSeconds * _sampleRate;
            if (moments < 1) _level = target;
            _step = (target - _level) / Math.Max(1, moments);
        }
    }

    /// <summary>Ändert die nächsten Werte; die Kanäle eines Augenblicks stehen hintereinander.</summary>
    public void Apply(Span<float> samples)
    {
        lock (_lock)
        {
            for (int start = 0; start < samples.Length; start += _channels)
            {
                double left = _target - _level;
                _level = Math.Abs(left) <= Math.Abs(_step) ? _target : _level + _step;
                foreach (ref float sample in samples.Slice(start, Math.Min(_channels, samples.Length - start))) sample *= (float)_level;
            }
        }
    }
}
