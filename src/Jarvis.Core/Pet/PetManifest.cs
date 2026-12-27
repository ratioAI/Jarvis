using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Text.Json;

namespace Jarvis.Core.Pet;

/// <summary>Eine Bildfolge: Ordnername, Länge und in welcher Grundhaltung sie beginnt und endet.</summary>
/// <param name="Hold">Bildnummer ab 1, auf der der Abspieler stehen bleiben darf, solange der Anlass andauert.</param>
public sealed record PetClip(string Name, int Frames, bool Loop, int? Hold, string Start, string End)
{
    /// <summary>Je Bild, um wie viele Bildpunkte es neben seinem Platz steht; null, wenn es dort bleibt.</summary>
    public IReadOnlyList<int>? Shift { get; init; }
    /// <summary>Je Bild, wo der Ball ist; null, wenn in der Folge keiner vorkommt.</summary>
    public IReadOnlyList<PetBall?>? Ball { get; init; }
    /// <summary>Zu jedem Bild liegt eine Lichtkarte, die sagt, aus welcher Richtung sein Licht kommt.</summary>
    public bool IsLit { get; init; }
    /// <summary>
    /// Je Bild, wie viele Bildpunkte sich etwas bis zum nächsten höchstens bewegt; so ist seine Bewegungskarte zu lesen.
    /// 0, wenn sich nichts bewegt, und null, wenn zu der Folge keine Karten gehören.
    /// </summary>
    public IReadOnlyList<double>? Motion { get; init; }
}

/// <summary>
/// Größe der Lichtkarten. Rot, Grün und Blau sind der Anteil des Lichts von hinten, von links und aus der Nähe
/// (siehe <see cref="PetLight"/>); was zu Weiß fehlt, kommt von vorn.
/// </summary>
public sealed record PetLightMap(int Width, int Height);

/// <summary>
/// Größe der Bewegungskarten. Rot und Grün sagen, wie weit eine Stelle bis zum nächsten Bild nach rechts und nach unten
/// rückt (128 heißt gar nicht), Blau, in welchem der beiden Bilder sie zu sehen ist (siehe <see cref="PetClip.Motion"/>).
/// </summary>
public sealed record PetMotionMap(int Width, int Height);

/// <summary>
/// Der Ball in einem Bild: seine Mitte in Bildpunkten, gemessen im Bild auf dem Platz des Haustiers, und welches seiner
/// eigenen Bilder (ab 1) ihn so weit gerollt zeigt.
/// </summary>
public readonly record struct PetBall(int X, int Y, int Number);

/// <summary>Die Bilder des Balls: eine Umdrehung in <paramref name="Frames"/> quadratischen Bildern.</summary>
public sealed record PetToy(int Frames, int Size);

/// <summary>Ein Bild einer Folge; <paramref name="Number"/> zählt ab 1 wie die Dateinamen.</summary>
public readonly record struct PetFrame(string Clip, int Number);

/// <summary>Lage des Bilds auf der Bühne.</summary>
public readonly record struct PetBox(double Left, double Top, double Width, double Height);

/// <summary>
/// Namen der Folgen, die das Haustier von sich aus wählt. Sit, Lie, Sleep, SideUp, Side, Loaf, Curl, Back und Stand heißen
/// zugleich die Haltungen: sitzen, wach auf den Pfoten liegen, so schlafen, mit erhobenem Kopf auf der Seite liegen und so
/// schlafen, mit untergeschlagenen Pfoten dösen, eingerollt und auf dem Rücken schlafen, stehen.
/// </summary>
public static class PetClips
{
    public const string Sit = "sit";
    public const string Blink = "blink";
    public const string SlowBlink = "slow_blink";
    public const string LickNose = "lick_nose";
    public const string TurnRight = "turn_right";
    public const string TurnLeft = "turn_left";
    public const string LookUp = "look_up";
    public const string LookAtYou = "look_at_you";
    public const string TailTwitch = "tail_twitch";
    public const string LieDown = "lie_down";
    public const string Lie = "lie";
    public const string SitUp = "sit_up";
    public const string FallAsleep = "fall_asleep";
    public const string Sleep = "sleep";
    public const string SleepEar = "sleep_ear";
    public const string Wake = "wake";
    public const string StartleLying = "startle_lying";
    public const string RollOver = "roll_over";
    public const string FlopOver = "flop_over";
    public const string SideUp = "side_up";
    public const string SettleSide = "settle_side";
    public const string Side = "side";
    public const string SideEar = "side_ear";
    public const string WakeSide = "wake_side";
    public const string StartleSide = "startle_side";
    public const string RiseSide = "rise_side";
    public const string TuckPaws = "tuck_paws";
    public const string Loaf = "loaf";
    public const string LoafEar = "loaf_ear";
    public const string UntuckPaws = "untuck_paws";
    public const string StartleLoaf = "startle_loaf";
    public const string CurlUp = "curl_up";
    public const string Curl = "curl";
    public const string CurlEar = "curl_ear";
    public const string Uncurl = "uncurl";
    public const string StartleCurl = "startle_curl";
    public const string RollBack = "roll_back";
    public const string Back = "back";
    public const string BackEar = "back_ear";
    public const string WakeBack = "wake_back";
    public const string StartleBack = "startle_back";
    public const string StretchLie = "stretch_lie";
    public const string StandUp = "stand_up";
    public const string Stand = "stand";
    public const string SitDown = "sit_down";
    public const string Lower = "lower";
    public const string Circle = "circle";
    public const string LookAround = "look_around";
    public const string Arch = "arch";
    public const string Bow = "bow";
    public const string Stroll = "stroll";
    public const string Ball = "ball";
    public const string BallLie = "ball_lie";
    public const string GazeLeft = "gaze_left";
    public const string GazeRight = "gaze_right";
    public const string Listen = "listen";
    public const string GazeDown = "gaze_down";
    public const string GazeLeftLie = "gaze_left_lie";
    public const string GazeRightLie = "gaze_right_lie";
    public const string ListenLie = "listen_lie";
    public const string GazeDownLie = "gaze_down_lie";
    public const string GazeSideUp = "gaze_side_up";
    public const string GazeLeftStand = "gaze_left_stand";
    public const string GazeRightStand = "gaze_right_stand";
    public const string GazeDownStand = "gaze_down_stand";
    public const string LookUpStand = "look_up_stand";
    public const string LookingUp = "looking_up";
    public const string LookingUpStand = "looking_up_stand";
    public const string LookingAtYou = "looking_at_you";
    public const string StrokeBegin = "pet_begin";
    public const string Stroked = "petted";
    public const string StrokeEnd = "pet_end";
    public const string StrokeBeginLie = "pet_begin_lie";
    public const string StrokedLie = "petted_lie";
    public const string StrokeEndLie = "pet_end_lie";
    public const string StrokeBeginStand = "pet_begin_stand";
    public const string StrokedStand = "petted_stand";
    public const string StrokeEndStand = "pet_end_stand";
    public const string StrokeSideUp = "pet_side_up";
    public const string StrokeSleep = "pet_sleep";
    public const string StrokeSide = "pet_side";
    public const string StrokeLoaf = "pet_loaf";
    public const string StrokeCurl = "pet_curl";
    public const string StrokeBack = "pet_back";
}

/// <summary>
/// Inhalt von pet.json: welche Bildfolgen im Ordner „pet“ liegen und wie groß sie sind.
/// Der Ordner wird von Hand kopiert, deshalb prüft <see cref="TryLoad"/>, ob jede genannte Datei da ist, und
/// <see cref="Preload"/>, ob sie ganz ist.
/// </summary>
public sealed class PetManifest
{
    public const string FileName = "pet.json";
    /// <summary>Ordner mit den Bildern des Balls; keine Folge darf so heißen.</summary>
    public const string BallFolder = "ball_frames";
    /// <summary>Ordner mit den Bildern im Licht des Zimmers am Abend und am Tag.</summary>
    public const string EveningLook = "evening", DayLook = "day";

    private const int SupportedVersion = 1;
    private const int MaxFps = 60;
    private const int MaxPixels = 4096;
    private const int MaxFrames = 9999;
    private const int MaxNameLength = 40;
    /// <summary>Weiter weg als zwei Bildschirmbreiten ist nichts mehr zu sehen.</summary>
    private const int MaxDistance = 8192;

    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] PngEnd = [0, 0, 0, 0, 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82];
    /// <summary>Signatur, Blocklänge, „IHDR“, Breite und Höhe.</summary>
    private const int PngHeadLength = 24;
    /// <summary>Mehr als eine Datei auf einmal bestellt, liest auch eine Festplatte doppelt so schnell; noch mehr bringt kaum etwas.</summary>
    private const int ParallelReads = 4;
    private const int ReadBufferSize = 1 << 20;

    /// <summary>Der Ordner „pet“ selbst; von hier aus nennen Meldungen eine Datei.</summary>
    private string _root = "";

    /// <summary>Ohne Dateiprüfung: für Tests und für Code, der die Dateien schon geprüft hat.</summary>
    public PetManifest(int fps, int width, int height, int feetY, int heightPx, IReadOnlyList<PetClip> clips, PetToy? toy = null)
    {
        Fps = fps;
        Width = width;
        Height = height;
        FeetY = feetY;
        HeightPx = heightPx;
        Clips = clips;
        Toy = toy;
    }

    public int Fps { get; }
    public int Width { get; }
    public int Height { get; }
    /// <summary>Bildzeile (0 = oben) der Pfotenunterkante.</summary>
    public int FeetY { get; }
    /// <summary>Höhe des Haustiers im Ruhebild, in Bildpixeln.</summary>
    public int HeightPx { get; }
    public IReadOnlyList<PetClip> Clips { get; }
    public PetToy? Toy { get; }
    /// <summary>In diesem Ordner liegen die Bilder des gewählten Aussehens.</summary>
    public string Folder { get; private set; } = "";
    /// <summary>In welchem Licht die Bilder aufgenommen sind; leer, wenn pet.json dazu nichts sagt.</summary>
    public string Look { get; private set; } = "";
    public PetLightMap? LightMap { get; private init; }
    public PetMotionMap? MotionMap { get; private init; }

    public PetClip? Find(string name) => Clips.FirstOrDefault(clip => clip.Name == name);

    public static string FramePath(string folder, PetFrame frame) =>
        Path.Combine(folder, frame.Clip, $"{frame.Number:D4}.png");

    /// <summary>Lichtkarte zu einem Bild; es gibt sie nur in Folgen mit <see cref="PetClip.IsLit"/>.</summary>
    public static string LightPath(string folder, PetFrame frame) =>
        Path.Combine(folder, frame.Clip, $"{frame.Number:D4}-light.png");

    /// <summary>Karte, wohin sich jede Stelle bis zum nächsten Bild bewegt; es gibt sie, wo <see cref="PetClip.Motion"/> über 0 ist.</summary>
    public static string MotionPath(string folder, PetFrame frame) =>
        Path.Combine(folder, frame.Clip, $"{frame.Number:D4}-motion.png");

    /// <summary>Das Bild, auf das sich <paramref name="frame"/> zubewegt; null, wenn es dabei stillsteht oder nichts darüber bekannt ist.</summary>
    public PetFrame? FindNext(PetFrame frame)
    {
        if (Find(frame.Clip) is not { Motion: { } motion } clip || motion[frame.Number - 1] <= 0) return null;
        if (frame.Number < clip.Frames) return frame with { Number = frame.Number + 1 };
        return clip.Loop ? frame with { Number = 1 } : null;
    }

    /// <summary>Das Bild, aus dem sich <paramref name="frame"/> heranbewegt; null, wenn es davor stillstand oder die Folge erst beginnt.</summary>
    public PetFrame? FindPrevious(PetFrame frame)
    {
        if (Find(frame.Clip) is not { } clip || (frame.Number == 1 && !clip.Loop)) return null;
        var previous = frame with { Number = frame.Number == 1 ? clip.Frames : frame.Number - 1 };
        return FindNext(previous) is null ? null : previous;
    }

    /// <summary>
    /// Lage auf der Bühne: Das Haustier wird <paramref name="shownHeight"/> hoch, seine Pfoten stehen auf
    /// <paramref name="pawLineY"/>, der rechte Bildrand liegt auf <paramref name="rightEdge"/>.
    /// Gerechnet aus den Maßen der Beschreibung, damit die Lage gleich bleibt, wenn in anderer Größe gerendert wird.
    /// </summary>
    public PetBox Place(double rightEdge, double pawLineY, double shownHeight)
    {
        double scale = shownHeight / HeightPx;
        double width = Width * scale;
        return new PetBox(rightEdge - width, pawLineY - FeetY * scale, width, Height * scale);
    }

    /// <summary>Lage eines Bilds, wenn sein Platz bei <paramref name="home"/> ist: Unterwegs rückt es zur Seite.</summary>
    public PetBox PlaceFrame(PetBox home, PetFrame frame) =>
        home with { Left = home.Left + ShiftOf(frame) * home.Width / Width };

    /// <summary>Um wie viele Bildpunkte ein Bild neben seinem Platz steht.</summary>
    public int ShiftOf(PetFrame frame) => Find(frame.Clip)?.Shift?[frame.Number - 1] ?? 0;

    /// <summary>Bild und Lage des Balls zu einem Bild des Haustiers; null, wenn gerade keiner zu sehen ist.</summary>
    public (PetFrame Frame, PetBox Box)? PlaceBall(PetBox home, PetFrame frame)
    {
        if (Toy is not { } toy || Find(frame.Clip)?.Ball?[frame.Number - 1] is not { } ball) return null;
        double scale = home.Width / Width, half = toy.Size / 2.0;
        var box = new PetBox(home.Left + (ball.X - half) * scale, home.Top + (ball.Y - half) * scale, toy.Size * scale, toy.Size * scale);
        return (new PetFrame(BallFolder, ball.Number), box);
    }

    /// <summary>Das Bild des Balls zu einem Bild des Haustiers; null, wenn gerade keiner zu sehen ist.</summary>
    public PetFrame? FindBall(PetFrame frame) =>
        Toy is not null && Find(frame.Clip)?.Ball?[frame.Number - 1] is { } ball ? new PetFrame(BallFolder, ball.Number) : null;

    /// <summary>
    /// Liest pet.json für das Aussehen <paramref name="look"/>. Gibt null zurück, wenn etwas fehlt oder nicht passt;
    /// <paramref name="problem"/> nennt dann den Grund für das Protokoll.
    /// </summary>
    /// <param name="look">Name des Unterordners. Kennt pet.json ihn nicht, gilt der erste genannte.</param>
    public static PetManifest? TryLoad(string folder, string look, out string problem)
    {
        try
        {
            if (!Directory.Exists(folder))
            {
                problem = "Ordner pet fehlt";
                return null;
            }
            string file = Path.Combine(folder, FileName);
            if (!File.Exists(file))
            {
                problem = "pet.json fehlt";
                return null;
            }
            var manifest = Parse(File.ReadAllBytes(file), out var looks, out problem);
            if (manifest is null) return null;
            manifest.Look = looks.Contains(look) ? look : looks.FirstOrDefault() ?? "";
            manifest.Folder = Path.Combine(folder, manifest.Look);
            manifest._root = folder;
            problem = manifest.FindMissingFile() ?? "";
            return problem.Length == 0 ? manifest : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            problem = "Ordner pet ist nicht lesbar: " + ex.Message;
            return null;
        }
    }

    /// <summary>
    /// Liest alles zu diesen Bildern einmal ganz, damit Windows es danach aus dem Speicher liefert, und prüft es dabei. Nennt
    /// die erste beschädigte Datei oder null. Gelesen wird in der Reihenfolge der Bilder, denn so liegen sie auch auf der Festplatte.
    /// </summary>
    public string? Preload(IEnumerable<PetFrame> frames, CancellationToken cancellation = default)
    {
        var files = frames.SelectMany(frame => FindBall(frame) is { } ball ? new[] { frame, ball } : [frame]).Distinct().SelectMany(FilesOf);
        return Partitioner.Create(files, EnumerablePartitionerOptions.NoBuffering)
            .AsParallel().AsOrdered().WithDegreeOfParallelism(ParallelReads).WithCancellation(cancellation)
            .Select(file =>
            {
                // WithCancellation allein fragt nur alle paar Dutzend Dateien nach.
                cancellation.ThrowIfCancellationRequested();
                return DescribeDamage(file);
            })
            .FirstOrDefault(damage => damage is not null);
    }

    private static PetManifest? Parse(byte[] utf8Json, out IReadOnlyList<string> looks, out string problem)
    {
        looks = [];
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(utf8Json);
        }
        catch (JsonException)
        {
            problem = "pet.json ist kein gültiges JSON";
            return null;
        }
        using (document) return ParseRoot(document.RootElement, out looks, out problem);
    }

    private static PetManifest? ParseRoot(JsonElement root, out IReadOnlyList<string> looks, out string problem)
    {
        looks = [];
        if (root.ValueKind != JsonValueKind.Object)
        {
            problem = "pet.json ist kein gültiges JSON";
            return null;
        }
        if (!TryInt(root, "version", out int version)) return Fail("version", out problem);
        if (version != SupportedVersion)
        {
            problem = $"pet.json: Version {version} kennt diese Konsole nicht";
            return null;
        }
        if (!TryInt(root, "fps", out int fps) || fps is < 1 or > MaxFps) return Fail("fps", out problem);
        if (!TryInt(root, "width", out int width) || width is < 1 or > MaxPixels) return Fail("width", out problem);
        if (!TryInt(root, "height", out int height) || height is < 1 or > MaxPixels) return Fail("height", out problem);
        if (!TryInt(root, "feet_y", out int feetY) || feetY < 1 || feetY > height) return Fail("feet_y", out problem);
        if (!TryInt(root, "height_px", out int heightPx) || heightPx < 1 || heightPx > height) return Fail("height_px", out problem);
        if (!TryToy(root, out var toy)) return Fail("ball", out problem);
        if (!TryLooks(root, out looks)) return Fail("looks", out problem);
        if (!TryMapSize(root, "light", out var light)) return Fail("light", out problem);
        if (!TryMapSize(root, "motion", out var motion)) return Fail("motion", out problem);
        if (ParseClips(root, toy, out problem) is not { } clips) return null;
        if (light is null && clips.Any(clip => clip.IsLit)) return Fail("lit", out problem);
        if (motion is null && clips.Any(clip => clip.Motion is not null)) return Fail("motion", out problem);
        return new PetManifest(fps, width, height, feetY, heightPx, clips, toy)
        {
            LightMap = light is var (lightWidth, lightHeight) ? new PetLightMap(lightWidth, lightHeight) : null,
            MotionMap = motion is var (motionWidth, motionHeight) ? new PetMotionMap(motionWidth, motionHeight) : null,
        };
    }

    /// <summary>Ohne den Eintrag „looks“ liegen die Folgen direkt neben pet.json und sehen in jedem Zimmer gleich aus.</summary>
    private static bool TryLooks(JsonElement root, out IReadOnlyList<string> looks)
    {
        looks = [];
        if (!root.TryGetProperty("looks", out var list)) return true;
        if (list.ValueKind != JsonValueKind.Array) return false;
        looks = [.. list.EnumerateArray().Select(look => look.ValueKind == JsonValueKind.String ? look.GetString() ?? "" : "")];
        return looks.Count > 0 && looks.All(IsPlainName);
    }

    /// <summary>Größe der Licht- oder Bewegungskarten; fehlt der Eintrag, gibt es keine, und das ist kein Fehler.</summary>
    private static bool TryMapSize(JsonElement root, string name, out (int Width, int Height)? size)
    {
        size = null;
        if (!root.TryGetProperty(name, out var map) || map.ValueKind == JsonValueKind.Null) return true;
        if (map.ValueKind != JsonValueKind.Object
            || !TryInt(map, "width", out int width) || width is < 1 or > MaxPixels
            || !TryInt(map, "height", out int height) || height is < 1 or > MaxPixels) return false;
        size = (width, height);
        return true;
    }

    /// <summary>Ohne den Eintrag „ball“ gibt es keinen Ball; das ist kein Fehler.</summary>
    private static bool TryToy(JsonElement root, out PetToy? toy)
    {
        toy = null;
        if (!root.TryGetProperty("ball", out var ball) || ball.ValueKind == JsonValueKind.Null) return true;
        if (ball.ValueKind != JsonValueKind.Object
            || !TryInt(ball, "frames", out int frames) || frames is < 1 or > MaxFrames
            || !TryInt(ball, "size", out int size) || size is < 1 or > MaxPixels) return false;
        toy = new PetToy(frames, size);
        return true;
    }

    private static List<PetClip>? ParseClips(JsonElement root, PetToy? toy, out string problem)
    {
        problem = "";
        if (!root.TryGetProperty("clips", out var list) || list.ValueKind != JsonValueKind.Array)
        {
            problem = Invalid("clips");
            return null;
        }
        var clips = new List<PetClip>();
        foreach (var entry in list.EnumerateArray())
        {
            if (ParseClip(entry, clips, toy, out problem) is not { } clip) return null;
            clips.Add(clip);
        }
        if (clips.Any(clip => clip is { Name: PetClips.Sit, Loop: true, Start: PetClips.Sit, End: PetClips.Sit })) return clips;
        problem = "pet.json: die Schleife sit fehlt";
        return null;
    }

    private static PetClip? ParseClip(JsonElement entry, List<PetClip> known, PetToy? toy, out string problem)
    {
        if (entry.ValueKind != JsonValueKind.Object) return FailClip("clips", out problem);
        string? name = entry.TryGetProperty("name", out var nameValue) && nameValue.ValueKind == JsonValueKind.String
            ? nameValue.GetString()
            : null;
        // Der Name wird zum Ordnernamen: nur Zeichen, die in keinem Pfad etwas bedeuten, und jeder Name nur einmal.
        if (name is null || !IsPlainName(name) || name == BallFolder || known.Any(clip => clip.Name == name))
        {
            problem = $"pet.json: Folgenname „{name}“ ist ungültig";
            return null;
        }
        if (!TryInt(entry, "frames", out int frames) || frames is < 1 or > MaxFrames) return FailClip("frames", out problem);
        if (!entry.TryGetProperty("loop", out var loop) || loop.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            return FailClip("loop", out problem);

        int? hold = null;
        if (entry.TryGetProperty("hold", out var holdValue) && holdValue.ValueKind != JsonValueKind.Null)
        {
            if (!TryInt(entry, "hold", out int number) || number < 1 || number > frames) return FailClip("hold", out problem);
            hold = number;
        }
        bool isLit = entry.TryGetProperty("lit", out var lit) && lit.ValueKind == JsonValueKind.True;
        if (!isLit && lit.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.False)) return FailClip("lit", out problem);
        if (!TryPose(entry, "start", out string start)) return FailClip("start", out problem);
        if (!TryPose(entry, "end", out string end)) return FailClip("end", out problem);

        IReadOnlyList<int>? shift = null;
        if (entry.TryGetProperty("x", out var shifts) && shifts.ValueKind != JsonValueKind.Null)
        {
            shift = ParseList(shifts, frames, (Parser<int>)TryDistance);
            if (shift is null) return FailClip("x", out problem);
        }
        IReadOnlyList<double>? motion = null;
        if (entry.TryGetProperty("motion", out var ways) && ways.ValueKind != JsonValueKind.Null)
        {
            motion = ParseList(ways, frames, (Parser<double>)TryWay);
            if (motion is null) return FailClip("motion", out problem);
        }
        IReadOnlyList<PetBall?>? track = null;
        if (entry.TryGetProperty("ball", out var spots) && spots.ValueKind != JsonValueKind.Null)
        {
            track = ParseList(spots, frames, (JsonElement spot, out PetBall? value) => TryBall(spot, toy, out value));
            if (track is null) return FailClip("ball", out problem);
        }

        problem = "";
        return new PetClip(name, frames, loop.GetBoolean(), hold, start, end) { Shift = shift, Ball = track, IsLit = isLit, Motion = motion };
    }

    private delegate bool Parser<T>(JsonElement element, out T value);

    /// <summary>Eine Liste mit genau einem Eintrag je Bild; null, wenn sie anders lang ist oder ein Eintrag nicht passt.</summary>
    private static List<T>? ParseList<T>(JsonElement list, int count, Parser<T> parse)
    {
        if (list.ValueKind != JsonValueKind.Array || list.GetArrayLength() != count) return null;
        var values = new List<T>(count);
        foreach (var element in list.EnumerateArray())
        {
            if (!parse(element, out var value)) return null;
            values.Add(value);
        }
        return values;
    }

    private static bool TryDistance(JsonElement element, out int value)
    {
        value = 0;
        return element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out value) && value is >= -MaxDistance and <= MaxDistance;
    }

    private static bool TryWay(JsonElement element, out double value)
    {
        value = 0;
        return element.ValueKind == JsonValueKind.Number && element.TryGetDouble(out value) && value is >= 0 and <= MaxDistance;
    }

    private static bool TryBall(JsonElement spot, PetToy? toy, out PetBall? value)
    {
        value = null;
        if (spot.ValueKind == JsonValueKind.Null) return true;
        if (toy is null || ParseList(spot, 3, (Parser<int>)TryDistance) is not { } numbers || numbers[2] < 1 || numbers[2] > toy.Frames)
            return false;
        value = new PetBall(numbers[0], numbers[1], numbers[2]);
        return true;
    }

    private static string Invalid(string field) => $"pet.json: „{field}“ ist ungültig";

    private static PetManifest? Fail(string field, out string problem)
    {
        problem = Invalid(field);
        return null;
    }

    private static PetClip? FailClip(string field, out string problem)
    {
        problem = Invalid(field);
        return null;
    }

    private static bool TryInt(JsonElement parent, string name, out int value)
    {
        value = 0;
        return parent.TryGetProperty(name, out var element)
            && element.ValueKind == JsonValueKind.Number
            && element.TryGetInt32(out value);
    }

    private static bool TryPose(JsonElement parent, string name, out string pose)
    {
        pose = parent.TryGetProperty(name, out var element) && element.ValueKind == JsonValueKind.String
            ? element.GetString() ?? ""
            : "";
        return IsPlainName(pose);
    }

    private static bool IsPlainName(string name) =>
        name.Length is >= 1 and <= MaxNameLength
        && name.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '_');

    /// <summary>
    /// Nennt die erste Datei, die fehlt; null, wenn alle da sind. Vergleicht nur mit dem Inhaltsverzeichnis der Ordner, denn
    /// jede Datei zu öffnen dauert auf einer Festplatte nach dem Hochfahren eine halbe Minute.
    /// </summary>
    private string? FindMissingFile()
    {
        var present = Directory.EnumerateFiles(Folder, "*.png", SearchOption.AllDirectories).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return Clips.SelectMany(clip => FramesOf(clip.Name, clip.Frames)).Concat(FramesOf(BallFolder, Toy?.Frames ?? 0))
            .SelectMany(FilesOf).Where(file => !present.Contains(file.Path))
            .Select(file => DescribeMissing(file.Path)).FirstOrDefault();
    }

    private string DescribeMissing(string path) => Path.GetRelativePath(_root, path) + " fehlt";

    /// <summary>Die Dateien, die zu einem Bild gehören: das Bild selbst und seine Karten.</summary>
    private IEnumerable<ImageFile> FilesOf(PetFrame frame)
    {
        if (Toy is { } toy && frame.Clip == BallFolder)
        {
            yield return new ImageFile(FramePath(Folder, frame), toy.Size, toy.Size);
            yield break;
        }
        yield return new ImageFile(FramePath(Folder, frame), Width, Height);
        var clip = Find(frame.Clip);
        if (LightMap is { } light && clip is { IsLit: true }) yield return new ImageFile(LightPath(Folder, frame), light.Width, light.Height);
        if (MotionMap is { } motion && clip?.Motion?[frame.Number - 1] > 0) yield return new ImageFile(MotionPath(Folder, frame), motion.Width, motion.Height);
    }

    private readonly record struct ImageFile(string Path, int Width, int Height);

    private static IEnumerable<PetFrame> FramesOf(string name, int count) =>
        Enumerable.Range(1, count).Select(number => new PetFrame(name, number));

    /// <summary>Was an der Datei nicht stimmt; null, wenn sie ganz ist.</summary>
    private string? DescribeDamage(ImageFile file)
    {
        string shown = Path.GetRelativePath(_root, file.Path);
        try
        {
            if (!File.Exists(file.Path)) return DescribeMissing(file.Path);
            return IsWholePng(file)
                ? null
                : $"{shown} ist unvollständig oder kein PNG mit {file.Width}×{file.Height}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return $"{shown} ist nicht lesbar: {ex.Message}";
        }
    }

    /// <summary>
    /// Liest die ganze Datei und prüft Anfang und Ende, ohne sie zu dekodieren: Ein abgebrochenes Kopieren hinterlässt
    /// eine Datei ohne den Schlussblock.
    /// </summary>
    private static bool IsWholePng(ImageFile file)
    {
        using var stream = new FileStream(file.Path, FileMode.Open, FileAccess.Read, FileShare.Read);
        stream.CopyTo(Stream.Null, ReadBufferSize);
        stream.Position = 0;
        if (stream.Length < PngHeadLength + PngEnd.Length) return false;

        Span<byte> head = stackalloc byte[PngHeadLength];
        stream.ReadExactly(head);
        if (!head[..8].SequenceEqual(PngSignature) || !head[12..16].SequenceEqual("IHDR"u8)) return false;
        if (BinaryPrimitives.ReadInt32BigEndian(head[16..]) != file.Width || BinaryPrimitives.ReadInt32BigEndian(head[20..]) != file.Height)
            return false;

        Span<byte> end = stackalloc byte[PngEnd.Length];
        stream.Seek(-PngEnd.Length, SeekOrigin.End);
        stream.ReadExactly(end);
        return end.SequenceEqual(PngEnd);
    }
}
