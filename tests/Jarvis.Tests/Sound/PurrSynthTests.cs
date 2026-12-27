using Jarvis.Core.Sound;

namespace Jarvis.Tests.Sound;

public class PurrSynthTests
{
    private static readonly float[] Purr = PurrSynth.Render();

    [Fact]
    public void Render_LoopsWithoutAClick()
    {
        Assert.InRange(Purr.Length / (double)PurrSynth.SampleRate, 8, 20);
        Assert.Equal(0, Purr[0], 0.0002);
        Assert.Equal(0, Purr[^1], 0.0002);
        double biggestStep = Purr.Zip(Purr.Skip(1), (a, b) => Math.Abs(b - a)).Max();
        Assert.InRange(biggestStep, 0, 0.008);
    }

    [Fact]
    public void Render_IsQuietAndDeep()
    {
        // Ein echter Kater schnurrt sehr leise, still darf es aber nicht sein.
        Assert.InRange(Purr.Max(Math.Abs), 0.03, 0.06);
        // Fast alles liegt unter 300 Hz; was darüber liegt, klänge nach Rasseln.
        Assert.InRange(ShareBelow(300), 0.95, 1);
    }

    [Fact]
    public void Render_CanBeHeardOnATelevision()
    {
        // Fernseher geben unter 80 Hz kaum etwas wieder; ein Teil muss darüber liegen.
        Assert.InRange(1 - ShareBelow(80), 0.4, 1);
    }

    [Fact]
    public void Render_ThrobsLikeACat()
    {
        // Katzen schnurren mit 20 bis 30 Stößen je Sekunde: In diesem Abstand ähnelt sich die Lautstärke am meisten.
        var loudness = Loudness(Purr, 0.004);
        double mean = loudness.Average();
        double Alike(int shift) => Enumerable.Range(0, loudness.Length - shift).Sum(i => (loudness[i] - mean) * (loudness[i + shift] - mean));
        int best = Enumerable.Range(5, 15).MaxBy(Alike);
        Assert.InRange(1 / (best * 0.004), 20, 30);
    }

    [Fact]
    public void Render_BreathesInAndOut()
    {
        // Ruhig: je Minute 16 bis 30 Atemzüge, dazwischen wird es fast still.
        var loudness = Loudness(Purr, 0.1);
        double loudest = loudness.Max();
        int pauses = 0;
        for (int i = 1; i < loudness.Length; i++)
        {
            if (loudness[i] < 0.25 * loudest && loudness[i - 1] >= 0.25 * loudest) pauses++;
        }
        double breathsPerMinute = pauses / 2.0 / (Purr.Length / (double)PurrSynth.SampleRate) * 60;
        Assert.InRange(breathsPerMinute, 16, 30);
    }

    [Fact]
    public void Render_SoundsTheSameEveryTime() => Assert.Equal(Purr, PurrSynth.Render());

    private static double Energy(IEnumerable<float> samples) => samples.Sum(sample => (double)sample * sample);

    /// <summary>Welcher Teil der Kraft in Tönen unter dieser Höhe steckt, gemessen in ganzen Hertz an einer Sekunde nach der anderen.</summary>
    private static double ShareBelow(int hertz)
    {
        double below = 0, all = 0;
        foreach (var second in Purr.Chunk(PurrSynth.SampleRate).Where(chunk => chunk.Length == PurrSynth.SampleRate))
        {
            all += Energy(second);
            for (int tone = 0; tone < hertz; tone++)
            {
                // Goertzel: die Stärke eines einzelnen Tons.
                double turn = 2 * Math.Cos(2 * Math.PI * tone / second.Length), last = 0, before = 0;
                foreach (float sample in second) (last, before) = (sample + turn * last - before, last);
                below += (tone == 0 ? 1 : 2) * (last * last + before * before - turn * last * before) / second.Length;
            }
        }
        return below / all;
    }

    private static double[] Loudness(float[] samples, double seconds) =>
        [.. samples.Chunk((int)(seconds * PurrSynth.SampleRate)).Select(chunk => Math.Sqrt(Energy(chunk) / chunk.Length))];
}
