using System.Numerics;

namespace Jarvis.Core.Intro;

/// <summary>Zerlegt ein kurzes Stück Ton in seine Tonhöhen (schnelle Fourier-Transformation mit Hann-Fenster).</summary>
internal sealed class Spectrum
{
    private readonly int _size;
    private readonly double[] _window;
    private readonly Complex[] _turns;
    private readonly Complex[] _values;

    /// <param name="size">Anzahl der Samples; eine Zweierpotenz.</param>
    public Spectrum(int size)
    {
        if (!BitOperations.IsPow2(size)) throw new ArgumentException("Die Länge muss eine Zweierpotenz sein.", nameof(size));
        _size = size;
        _values = new Complex[size];
        _window = [.. Enumerable.Range(0, size).Select(i => 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (size - 1)))];
        _turns = [.. Enumerable.Range(0, size / 2).Select(i => Complex.FromPolarCoordinates(1, -2 * Math.PI * i / size))];
    }

    public int Bands => _size / 2 + 1;

    /// <summary>Stärke jeder Tonhöhe rund um <paramref name="center"/>; außerhalb der Aufnahme herrscht Stille.</summary>
    public double[] Measure(ReadOnlySpan<float> samples, int center)
    {
        int start = center - _size / 2;
        for (int i = 0; i < _size; i++)
        {
            int at = start + i;
            _values[ReverseBits(i)] = at >= 0 && at < samples.Length ? samples[at] * _window[i] : 0;
        }
        Transform();
        var bands = new double[Bands];
        for (int i = 0; i < bands.Length; i++) bands[i] = _values[i].Magnitude;
        return bands;
    }

    /// <summary>Setzt die vertauscht abgelegten Werte paarweise zu immer längeren Stücken zusammen.</summary>
    private void Transform()
    {
        for (int half = 1; half < _size; half *= 2)
        {
            int step = _size / (2 * half);
            for (int block = 0; block < _size; block += 2 * half)
            {
                for (int i = 0; i < half; i++)
                {
                    var low = _values[block + i];
                    var high = _values[block + half + i] * _turns[i * step];
                    _values[block + i] = low + high;
                    _values[block + half + i] = low - high;
                }
            }
        }
    }

    private int ReverseBits(int index)
    {
        int reversed = 0;
        for (int bit = 1; bit < _size; bit *= 2)
        {
            reversed = reversed * 2 + index % 2;
            index /= 2;
        }
        return reversed;
    }
}
