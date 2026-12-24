namespace Jarvis.Core.Pet;

/// <summary>
/// Hält dekodierte Bilder des Haustiers in einem begrenzten Speicher. Alle Folgen zusammen wären dekodiert
/// mehrere hundert Megabyte groß, deshalb bleibt nur, was gerade gebraucht wird oder eben zu sehen war.
/// Das Dekodieren kommt als Funktion herein; so laufen Grenze, Wunschliste und Fehlerfall ohne Oberfläche im Test.
/// Threadsicher: Die Oberfläche fragt und bestellt, ein Arbeits-Thread ruft <see cref="DecodeNext"/>.
/// </summary>
public sealed class FrameStore<T> where T : class
{
    private readonly string _folder;
    private readonly long _maxBytes;
    private readonly Func<string, (T Image, long Bytes)> _decode;

    private readonly object _gate = new();
    private readonly Dictionary<PetFrame, Entry> _frames = [];
    private IReadOnlyList<PetFrame> _wanted = [];
    private long _totalBytes;
    private long _clock;
    /// <summary>Zählt jedes Leeren: Ein Bild, dessen Dekodieren davor begann, wird danach verworfen.</summary>
    private int _generation;
    private bool _isDamaged;

    public FrameStore(string folder, long maxBytes, Func<string, (T Image, long Bytes)> decode)
    {
        _folder = folder;
        _maxBytes = maxBytes;
        _decode = decode;
    }

    /// <summary>
    /// Ein Bild ließ sich nicht dekodieren; der Text nennt Datei und Grund. Kommt höchstens einmal und auf dem Thread,
    /// der <see cref="DecodeNext"/> ruft. Danach liefert und dekodiert der Speicher nichts mehr.
    /// </summary>
    public event Action<string>? Damaged;

    public long TotalBytes
    {
        get { lock (_gate) return _totalBytes; }
    }

    /// <summary>Das dekodierte Bild oder null, wenn es (noch) nicht im Speicher liegt.</summary>
    public T? TryGet(PetFrame frame)
    {
        lock (_gate)
        {
            if (!_frames.TryGetValue(frame, out var entry)) return null;
            entry.LastUsed = ++_clock;
            return entry.Image;
        }
    }

    /// <summary>Ersetzt die Wunschliste; vorn steht, was am dringendsten gebraucht wird.</summary>
    public void Prepare(IReadOnlyList<PetFrame> wanted)
    {
        lock (_gate)
        {
            if (!_isDamaged) _wanted = [.. wanted];
        }
    }

    /// <summary>Dekodiert das erste gewünschte Bild, das noch fehlt. Gibt false zurück, wenn nichts zu tun ist.</summary>
    public bool DecodeNext()
    {
        PetFrame frame;
        int generation;
        lock (_gate)
        {
            if (_isDamaged) return false;
            int next = -1;
            for (int i = 0; i < _wanted.Count && next < 0; i++)
            {
                if (!_frames.ContainsKey(_wanted[i])) next = i;
            }
            if (next < 0) return false;
            frame = _wanted[next];
            generation = _generation;
        }

        string path = PetManifest.FramePath(_folder, frame);
        T image;
        long bytes;
        try
        {
            (image, bytes) = _decode(path);
        }
        // Bewusst jede Ausnahme: Ein kaputtes Bild meldet sich je nach Schaden mit ganz verschiedenen Typen,
        // und eine unbehandelte Ausnahme auf dem Arbeits-Thread würde die Konsole beenden.
        catch (Exception ex)
        {
            bool isFirst;
            lock (_gate)
            {
                isFirst = !_isDamaged;
                _isDamaged = true;
                Empty();
            }
            if (isFirst) Damaged?.Invoke($"{Path.GetRelativePath(_folder, path)}: {ex.Message}");
            return false;
        }

        lock (_gate)
        {
            if (_isDamaged || generation != _generation || _frames.ContainsKey(frame)) return !_isDamaged;
            _frames[frame] = new Entry(image, bytes) { LastUsed = ++_clock };
            _totalBytes += bytes;
            Evict(keep: frame);
        }
        return true;
    }

    /// <summary>Gibt alle Bilder frei und vergisst die Wunschliste, zum Beispiel solange ein Spiel läuft.</summary>
    public void Clear()
    {
        lock (_gate) Empty();
    }

    private void Empty()
    {
        _frames.Clear();
        _wanted = [];
        _totalBytes = 0;
        _generation++;
    }

    /// <summary>
    /// Wirft die am längsten nicht benutzten Bilder hinaus, bis die Grenze eingehalten ist. Was auf der Wunschliste
    /// steht, bleibt auch darüber hinaus: Lieber kurz zu viel Speicher als ein Bild, das im Takt fehlt.
    /// </summary>
    private void Evict(PetFrame keep)
    {
        while (_totalBytes > _maxBytes)
        {
            PetFrame? oldest = null;
            long oldestUse = long.MaxValue;
            foreach (var (frame, entry) in _frames)
            {
                if (entry.LastUsed >= oldestUse || frame == keep || _wanted.Contains(frame)) continue;
                oldest = frame;
                oldestUse = entry.LastUsed;
            }
            if (oldest is not { } victim) return;
            _totalBytes -= _frames[victim].Bytes;
            _frames.Remove(victim);
        }
    }

    private sealed class Entry(T image, long bytes)
    {
        public T Image { get; } = image;
        public long Bytes { get; } = bytes;
        public long LastUsed { get; set; }
    }
}
