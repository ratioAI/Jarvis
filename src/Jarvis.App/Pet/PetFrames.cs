using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Jarvis.Core.Pet;

namespace Jarvis.App.Pet;

/// <summary>Ein Bild mit seiner Lichtkarte und der Karte seiner Bewegung, soweit es sie zu dieser Folge gibt.</summary>
internal sealed record PetImage(BitmapSource Picture, BitmapSource? LightMap, BitmapSource? MotionMap);

/// <summary>
/// Dekodiert die Bilder des Haustiers auf einem eigenen Thread voraus, damit der UI-Thread nie auf eine Datei wartet.
/// Was bleibt und was weicht, entscheidet der <see cref="FrameStore{T}"/>.
/// </summary>
internal sealed class PetFrames : IDisposable
{
    private const int BytesPerPixel = 4;
    private const double Dpi = 96;

    private readonly PetManifest _manifest;
    private readonly FrameStore<PetImage> _store;
    // Wird nicht freigegeben: Der Arbeits-Thread kann noch darauf warten, wenn Dispose kommt; das Handle räumt die Laufzeit ab.
    private readonly AutoResetEvent _wake = new(false);
    private readonly object _gate = new();
    private TaskCompletionSource? _idle;
    private volatile bool _isDisposed;

    /// <param name="onDamaged">Ein Bild ließ sich nicht dekodieren; kommt einmal und auf dem Arbeits-Thread.</param>
    public PetFrames(PetManifest manifest, long maxBytes, Action<string> onDamaged)
    {
        _manifest = manifest;
        _store = new FrameStore<PetImage>(manifest.Folder, maxBytes, Load);
        _store.Damaged += onDamaged;
        new Thread(Work) { IsBackground = true, Name = "Haustier" }.Start();
    }

    public PetImage? TryGet(PetFrame frame) => _store.TryGet(frame);

    /// <summary>Bestellt Bilder vor; vorn steht, was am dringendsten gebraucht wird.</summary>
    public void Prepare(IReadOnlyList<PetFrame> wanted)
    {
        if (_isDisposed) return;
        _store.Prepare(wanted);
        _wake.Set();
    }

    /// <summary>Endet, sobald alles dekodiert ist, was bis zu diesem Aufruf bestellt wurde.</summary>
    public Task WhenIdle()
    {
        if (_isDisposed) return Task.CompletedTask;
        Task idle;
        lock (_gate)
        {
            _idle ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            idle = _idle.Task;
        }
        _wake.Set();
        return idle;
    }

    public void Clear() => _store.Clear();

    public void Dispose()
    {
        _isDisposed = true;
        _store.Clear();
        _wake.Set();
    }

    private void Work()
    {
        while (true)
        {
            _wake.WaitOne();
            // Vor dem Dekodieren merken, wer wartet: Wer erst währenddessen fragt, hat vielleicht gerade neu bestellt
            // und wird deshalb erst nach dem nächsten Durchgang benachrichtigt.
            TaskCompletionSource? waiting;
            lock (_gate)
            {
                waiting = _idle;
                _idle = null;
            }
            while (!_isDisposed && _store.DecodeNext()) { }
            waiting?.TrySetResult();
            if (_isDisposed) break;
        }
        lock (_gate)
        {
            _idle?.TrySetResult();
            _idle = null;
        }
    }

    private (PetImage Image, long Bytes) Load(PetFrame frame, string path)
    {
        bool isBall = frame.Clip == PetManifest.BallFolder;
        int width = isBall ? _manifest.Toy!.Size : _manifest.Width, height = isBall ? width : _manifest.Height;
        var picture = Decode(path, width, height);
        var lightMap = _manifest is { LightMap: { } light } && _manifest.Find(frame.Clip) is { IsLit: true }
            ? Decode(PetManifest.LightPath(_manifest.Folder, frame), light.Width, light.Height)
            : null;
        var motionMap = _manifest is { MotionMap: { } motion } && _manifest.FindNext(frame) is not null
            ? Decode(PetManifest.MotionPath(_manifest.Folder, frame), motion.Width, motion.Height)
            : null;
        return (new PetImage(picture, lightMap, motionMap), CountBytes(picture) + CountBytes(lightMap) + CountBytes(motionMap));
    }

    private static long CountBytes(BitmapSource? image) => image is null ? 0 : (long)image.PixelWidth * image.PixelHeight * BytesPerPixel;

    /// <summary>
    /// Lädt ein Bild vollständig in den Speicher und rechnet die Farben gleich mit der Deckkraft vor, wie WPF sie zeichnet.
    /// Sonst geschähe beides beim ersten Zeichnen auf dem UI-Thread.
    /// </summary>
    private static BitmapSource Decode(string path, int width, int height)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var decoder = BitmapDecoder.Create(file, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
        var frame = decoder.Frames[0];
        if (frame.PixelWidth != width || frame.PixelHeight != height)
            throw new InvalidDataException($"Bild ist {frame.PixelWidth}×{frame.PixelHeight} statt {width}×{height}");

        // In einen eigenen Puffer kopiert: Ein CachedBitmap hielte das dekodierte Ausgangsbild fest, jedes Bild läge doppelt im Speicher.
        var premultiplied = new FormatConvertedBitmap(frame, PixelFormats.Pbgra32, null, 0);
        int stride = width * BytesPerPixel;
        var pixels = new byte[stride * height];
        premultiplied.CopyPixels(pixels, stride, 0);
        var image = BitmapSource.Create(width, height, Dpi, Dpi, PixelFormats.Pbgra32, null, pixels, stride);
        image.Freeze();
        return image;
    }
}
