using System.Buffers.Binary;
using System.Text.Json.Nodes;
using Jarvis.Core.Pet;

namespace Jarvis.Tests.Pet;

public sealed class PetManifestTests : IDisposable
{
    /// <summary>Eine Beschreibung, wie die Blender-Seite sie schreibt, gekürzt auf zwei Haltungen.</summary>
    internal const string Agreed = """
        { "version": 1, "fps": 12, "width": 1040, "height": 760, "feet_y": 723, "height_px": 600,
          "clips": [
            { "name": "sit",         "frames": 48, "loop": true,  "hold": null, "start": "sit",  "end": "sit"  },
            { "name": "blink",       "frames": 8,  "loop": false, "hold": null, "start": "sit",  "end": "sit"  },
            { "name": "slow_blink",  "frames": 20, "loop": false, "hold": null, "start": "sit",  "end": "sit"  },
            { "name": "lick_nose",   "frames": 18, "loop": false, "hold": null, "start": "sit",  "end": "sit"  },
            { "name": "turn_right",  "frames": 30, "loop": false, "hold": null, "start": "sit",  "end": "sit"  },
            { "name": "turn_left",   "frames": 30, "loop": false, "hold": null, "start": "sit",  "end": "sit"  },
            { "name": "look_up",     "frames": 12, "loop": false, "hold": 7,    "start": "sit",  "end": "sit"  },
            { "name": "look_at_you", "frames": 12, "loop": false, "hold": 7,    "start": "sit",  "end": "sit"  },
            { "name": "tail_twitch", "frames": 16, "loop": false, "hold": null, "start": "sit",  "end": "sit"  },
            { "name": "lie_down",    "frames": 30, "loop": false, "hold": null, "start": "sit",  "end": "lie"  },
            { "name": "lie",         "frames": 36, "loop": true,  "hold": null, "start": "lie",  "end": "lie"  },
            { "name": "sit_up",      "frames": 32, "loop": false, "hold": null, "start": "lie",  "end": "sit"  } ] }
        """;

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "jarvis-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void TryLoad_ReadsTheAgreedFormat()
    {
        var pet = PetManifest.TryLoad(WritePet(), "evening", out string problem);
        Assert.Equal("", problem);
        Assert.Equal((12, 1040, 760, 723, 600, 12), (pet!.Fps, pet.Width, pet.Height, pet.FeetY, pet.HeightPx, pet.Clips.Count));
        Assert.Equal(new PetClip("look_up", 12, false, 7, "sit", "sit"), pet.Find("look_up"));
        Assert.Equal(new PetClip("lie_down", 30, false, null, "sit", "lie"), pet.Find("lie_down"));
        Assert.Null(pet.Find("loaf"));
    }

    [Theory]
    [InlineData("", "version", "2", "Version")]
    [InlineData("", "fps", "0", "fps")]
    [InlineData("", "fps", "\"zwölf\"", "fps")]
    [InlineData("", "feet_y", "761", "feet_y")]
    [InlineData("", "clips", "7", "clips")]
    [InlineData("blink", "name", "\"..\\\\logs\"", "Folgenname")]
    [InlineData("blink", "name", "\"sit\"", "Folgenname")]
    [InlineData("blink", "frames", "0", "frames")]
    [InlineData("look_up", "hold", "13", "hold")]
    [InlineData("sit", "name", "\"sat\"", "Schleife sit")]
    [InlineData("sit", "loop", "false", "Schleife sit")]
    public void TryLoad_RejectsWhatCannotPlay(string clip, string field, string json, string wordInProblem) =>
        Assert.Contains(wordInProblem, Problem(WritePet(spoil: (clip, field, json))));

    [Fact]
    public void TryLoad_FolderMissingEmptyOrBroken_SaysSo()
    {
        string pet = Path.Combine(_dir, "pet");
        Assert.Contains("Ordner pet fehlt", Problem(pet));
        Directory.CreateDirectory(pet);
        Assert.Contains("pet.json fehlt", Problem(pet));
        File.WriteAllText(Path.Combine(pet, "pet.json"), "{ \"version\": 1,");
        Assert.Contains("kein gültiges JSON", Problem(pet));
    }

    /// <summary>Auf einer Festplatte dauert das Öffnen aller Dateien nach dem Hochfahren eine halbe Minute.</summary>
    [Fact]
    public void TryLoad_DoesNotOpenThePictures()
    {
        string pet = WritePet();
        using var locked = new FileStream(Path.Combine(pet, "sit", "0030.png"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.NotNull(PetManifest.TryLoad(pet, "evening", out string problem));
        Assert.Equal("", problem);
    }

    [Fact]
    public void TryLoad_FrameMissing_NamesTheFile()
    {
        string pet = WritePet();
        File.Delete(Path.Combine(pet, "blink", "0008.png"));
        Assert.Contains(Path.Combine("blink", "0008.png") + " fehlt", Problem(pet));
    }

    [Fact]
    public void Preload_ChecksOnlyThePicturesItIsAskedFor()
    {
        string folder = WritePet();
        CutOff(folder, "blink", "0008.png");
        var pet = PetManifest.TryLoad(folder, "evening", out _)!;

        Assert.Null(pet.Preload([new PetFrame("sit", 1), new PetFrame("blink", 7)]));
        Assert.Contains(Path.Combine("blink", "0008.png"), pet.Preload([new PetFrame("sit", 1), new PetFrame("blink", 8)]));
    }

    /// <summary>Wer den Start überspringt, braucht die Bilder nicht mehr; die Festplatte soll dann für das Nächste frei sein.</summary>
    [Fact]
    public void Preload_Cancelled_StopsReading()
    {
        var pet = PetManifest.TryLoad(WritePet(), "evening", out _)!;
        using var skipped = new CancellationTokenSource();
        int read = 0;

        Assert.ThrowsAny<OperationCanceledException>(() => pet.Preload(CancelAfterTen(), skipped.Token));
        Assert.InRange(read, 10, 30);

        IEnumerable<PetFrame> CancelAfterTen()
        {
            for (int number = 1; number <= 48; number++)
            {
                if (++read == 10) skipped.Cancel();
                yield return new PetFrame("sit", number);
            }
        }
    }

    [Fact]
    public void Preload_FrameGoneSinceLoading_NamesTheFile()
    {
        string folder = WritePet();
        var pet = PetManifest.TryLoad(folder, "evening", out _)!;
        File.Delete(Path.Combine(folder, "sit", "0001.png"));

        Assert.Equal(Path.Combine("sit", "0001.png") + " fehlt", pet.Preload([new PetFrame("sit", 1)]));
    }

    [Fact]
    public void Preload_IncludesTheMapsAndTheBallOfAPicture()
    {
        string looks = WriteLooks();
        CutOff(looks, "evening", "blink", "0003-light.png");
        Assert.Contains("0003-light.png", Preload(looks, new PetFrame("blink", 3)));
        Directory.Delete(looks, recursive: true);

        string motion = WriteMotion();
        CutOff(motion, "blink", "0003-motion.png");
        Assert.Contains("0003-motion.png", Preload(motion, new PetFrame("blink", 3)));
        Assert.Null(Preload(motion, new PetFrame("blink", 2)));
        Directory.Delete(motion, recursive: true);

        string trip = WriteTrip();
        CutOff(trip, "ball_frames", "0024.png");
        Assert.Contains(Path.Combine("ball_frames", "0024.png"), Preload(trip, new PetFrame("fetch", 2)));
        Assert.Null(Preload(trip, new PetFrame("fetch", 1)));
    }

    [Fact]
    public void Preload_FrameStillBeingCopied_IsNotReadable()
    {
        string pet = WritePet();
        using var copying = new FileStream(Path.Combine(pet, "sit", "0030.png"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.Contains(Path.Combine("sit", "0030.png") + " ist nicht lesbar", Preload(pet, new PetFrame("sit", 30)));
    }

    [Fact]
    public void TryLoad_SeveralFramesMissing_NamesTheFirst()
    {
        string pet = WritePet();
        foreach (int number in new[] { 40, 12, 33 }) File.Delete(Path.Combine(pet, "sit", $"{number:0000}.png"));
        Assert.Contains(Path.Combine("sit", "0012.png") + " fehlt", Problem(pet));
    }

    [Fact]
    public void Preload_FrameCutOffByAnAbortedCopy_IsDamaged()
    {
        string pet = WritePet();
        CutOff(pet, "sit", "0030.png");
        Assert.Contains(Path.Combine("sit", "0030.png") + " ist unvollständig", Preload(pet, new PetFrame("sit", 30)));
    }

    [Fact]
    public void Preload_FrameOfAnotherSize_IsDamaged()
    {
        string pet = WritePet();
        File.WriteAllBytes(Path.Combine(pet, "sit", "0001.png"), FakePng(440, 380));
        Assert.Contains("1040×760", Preload(pet, new PetFrame("sit", 1)));
    }

    [Fact]
    public void TryLoad_KeepsClipsOfLaterStages()
    {
        string pet = WritePet();
        string file = Path.Combine(pet, "pet.json");
        var root = JsonNode.Parse(File.ReadAllText(file))!;
        root["sound"] = 1;
        root["clips"]!.AsArray().Add(JsonNode.Parse(
            "{ \"name\": \"loaf_down\", \"frames\": 2, \"loop\": false, \"hold\": null, \"start\": \"sit\", \"end\": \"loaf\" }"));
        File.WriteAllText(file, root.ToJsonString());
        WriteFrames(pet, "loaf_down", 2);

        var loaded = PetManifest.TryLoad(pet, "evening", out string problem);
        Assert.Equal("", problem);
        Assert.Equal(13, loaded!.Clips.Count);
    }

    [Fact]
    public void TryLoad_ReadsWhereItWalksAndWhereTheBallIs()
    {
        var pet = PetManifest.TryLoad(WriteTrip(), "evening", out string problem);
        Assert.Equal("", problem);
        Assert.Equal(new PetToy(24, 72), pet!.Toy);
        Assert.Equal([0, -40, 0], pet.Find("fetch")!.Shift);
        Assert.Equal(new PetBall?[] { new(-352, 600, 1), new(-385, 681, 24), null }, pet.Find("fetch")!.Ball);
        Assert.Null(pet.Find("sit")!.Shift);
        Assert.Null(pet.Find("sit")!.Ball);
    }

    [Theory]
    [InlineData("fetch", "x", "[0, 1]", "„x“")]                               // ein Wert zu wenig
    [InlineData("fetch", "x", "[0, 1.5, 0]", "„x“")]
    [InlineData("fetch", "x", "[0, 9000, 0]", "„x“")]
    [InlineData("fetch", "ball", "[null, null]", "„ball“")]
    [InlineData("fetch", "ball", "[[1, 2, 25], null, null]", "„ball“")]        // so viele Bilder hat der Ball nicht
    [InlineData("fetch", "ball", "[[1, 2], null, null]", "„ball“")]
    [InlineData("", "ball", "null", "„ball“")]                                // die Folge nennt einen Ball, den es nicht gibt
    [InlineData("", "ball", "{ \"frames\": 24, \"size\": 0 }", "„ball“")]
    [InlineData("blink", "name", "\"ball_frames\"", "Folgenname")]             // der Ordner gehört dem Ball
    public void TryLoad_RejectsATripThatDoesNotAddUp(string clip, string field, string json, string wordInProblem) =>
        Assert.Contains(wordInProblem, Problem(WriteTrip((clip, field, json))));

    [Fact]
    public void BallFrameMissingOrTooBig_NamesTheFile()
    {
        string pet = WriteTrip(), frame = Path.Combine(pet, "ball_frames", "0024.png");
        File.WriteAllBytes(frame, FakePng(1040, 760));
        Assert.Contains(Path.Combine("ball_frames", "0024.png") + " ist unvollständig oder kein PNG mit 72×72", Preload(pet, new PetFrame("fetch", 2)));
        File.Delete(frame);
        Assert.Contains(Path.Combine("ball_frames", "0024.png") + " fehlt", Problem(pet));
    }

    [Fact]
    public void Place_ShiftsHimAndPutsTheBallBesideHim()
    {
        PetClip fetch = new("fetch", 2, false, null, "sit", "sit") { Shift = [0, -100], Ball = [null, new(-352, 681, 5)] };
        var pet = new PetManifest(12, 1040, 760, 723, 600, [fetch], new PetToy(24, 72));
        var home = pet.Place(rightEdge: 1824, pawLineY: 520, shownHeight: 300);
        Assert.Equal(home, pet.PlaceFrame(home, new PetFrame("fetch", 1)));
        Assert.Equal(home with { Left = home.Left - 50 }, pet.PlaceFrame(home, new PetFrame("fetch", 2)));
        Assert.Null(pet.PlaceBall(home, new PetFrame("fetch", 1)));
        // Der Ball wird von seinem Platz aus gemessen und wandert nicht mit ihm mit.
        Assert.Equal((new PetFrame("ball_frames", 5), new PetBox(1110, 481, 36, 36)), pet.PlaceBall(home, new PetFrame("fetch", 2)));
    }

    [Fact]
    public void FindBall_KnowsWhichOfItsPicturesIsNeeded()
    {
        PetClip fetch = new("fetch", 2, false, null, "sit", "sit") { Ball = [null, new(-352, 681, 5)] };
        var pet = new PetManifest(12, 1040, 760, 723, 600, [fetch], new PetToy(24, 72));
        Assert.Null(pet.FindBall(new PetFrame("fetch", 1)));
        Assert.Equal(new PetFrame("ball_frames", 5), pet.FindBall(new PetFrame("fetch", 2)));
        Assert.Null(pet.FindBall(new PetFrame("sit", 1)));
    }

    [Fact]
    public void TryLoad_ReadsThePicturesOfTheChosenLook()
    {
        string pet = WriteLooks();

        var day = PetManifest.TryLoad(pet, "day", out string problem);
        Assert.Equal("", problem);
        Assert.Equal(Path.Combine(pet, "day"), day!.Folder);
        Assert.Equal(PetManifest.DayLook, day.Look);
        Assert.Equal(Path.Combine(pet, "evening"), PetManifest.TryLoad(pet, "evening", out _)!.Folder);
    }

    [Fact]
    public void TryLoad_LookMissing_TakesTheFirstOneAndSaysSo()
    {
        var pet = PetManifest.TryLoad(WriteLooks(), "night", out _)!;
        Assert.Equal(Path.Combine(_dir, "pet", "evening"), pet.Folder);
        Assert.Equal(PetManifest.EveningLook, pet.Look);
    }

    [Fact]
    public void TryLoad_WithoutLooks_ReadsTheFolderItself()
    {
        string pet = WritePet();
        var loaded = PetManifest.TryLoad(pet, "day", out _)!;
        Assert.Equal(pet, loaded.Folder);
        Assert.Equal("", loaded.Look);
    }

    [Fact]
    public void TryLoad_ReadsWhichClipsKnowWhereTheirLightComesFrom()
    {
        var pet = PetManifest.TryLoad(WriteLooks(), "evening", out string problem);
        Assert.Equal("", problem);
        Assert.Equal(new PetLightMap(260, 280), pet!.LightMap);
        Assert.True(pet.Find("blink")!.IsLit);
        Assert.False(pet.Find("sit")!.IsLit);
    }

    [Fact]
    public void TryLoad_LightMapMissing_NamesTheFile()
    {
        string pet = WriteLooks();
        File.Delete(Path.Combine(pet, "evening", "blink", "0003-light.png"));
        Assert.Contains(Path.Combine("evening", "blink", "0003-light.png") + " fehlt", Problem(pet));
    }

    [Theory]
    [InlineData("", "looks", "[]", "„looks“")]
    [InlineData("", "looks", "[\"..\"]", "„looks“")]
    [InlineData("", "looks", "\"day\"", "„looks“")]
    [InlineData("", "light", "{ \"width\": 0, \"height\": 280 }", "„light“")]
    [InlineData("", "light", "null", "„lit“")]                                 // die Folge nennt Lichtkarten, die keine Größe haben
    [InlineData("blink", "lit", "1", "„lit“")]
    public void TryLoad_RejectsLooksAndLightThatMakeNoSense(string clip, string field, string json, string wordInProblem) =>
        Assert.Contains(wordInProblem, Problem(WriteLooks((clip, field, json))));

    [Fact]
    public void LightPath_LiesBesideThePicture() =>
        Assert.Equal(Path.Combine("p", "sit", "0007-light.png"), PetManifest.LightPath("p", new PetFrame("sit", 7)));

    [Fact]
    public void TryLoad_ReadsHowFarItMovesBetweenThePictures()
    {
        var pet = PetManifest.TryLoad(WriteMotion(), "evening", out string problem);
        Assert.Equal("", problem);
        Assert.Equal(new PetMotionMap(130, 140), pet!.MotionMap);
        Assert.Equal([1.5, 0, 2, 3, 4, 5, 6, 0], pet.Find("blink")!.Motion);
        Assert.Null(pet.Find("sit")!.Motion);
    }

    [Fact]
    public void TryLoad_MotionMapMissing_NamesTheFile()
    {
        string pet = WriteMotion();
        File.Delete(Path.Combine(pet, "blink", "0003-motion.png"));
        Assert.Contains(Path.Combine("blink", "0003-motion.png") + " fehlt", Problem(pet));
    }

    [Theory]
    [InlineData("", "motion", "{ \"width\": 130, \"height\": 0 }", "„motion“")]
    [InlineData("", "motion", "null", "„motion“")]                             // die Folge nennt Karten, die keine Größe haben
    [InlineData("blink", "motion", "[1, 2]", "„motion“")]
    [InlineData("blink", "motion", "[-1, 0, 2, 3, 4, 5, 6, 0]", "„motion“")]
    [InlineData("blink", "motion", "[9000, 0, 2, 3, 4, 5, 6, 0]", "„motion“")]
    public void TryLoad_RejectsMotionThatDoesNotAddUp(string clip, string field, string json, string wordInProblem) =>
        Assert.Contains(wordInProblem, Problem(WriteMotion((clip, field, json))));

    [Fact]
    public void FindNextAndPrevious_KnowWhereEachPictureMovesToAndComesFrom()
    {
        PetClip loop = new("sit", 3, true, null, "sit", "sit") { Motion = [1, 1, 1] };
        PetClip once = new("blink", 3, false, null, "sit", "sit") { Motion = [1, 0, 1] };
        PetClip plain = new("lie", 3, true, null, "lie", "lie");
        var pet = new PetManifest(12, 1040, 760, 723, 600, [loop, once, plain]);
        Assert.Equal(new PetFrame("sit", 2), pet.FindNext(new("sit", 1)));
        Assert.Equal(new PetFrame("sit", 1), pet.FindNext(new("sit", 3)));
        Assert.Equal(new PetFrame("blink", 2), pet.FindNext(new("blink", 1)));
        Assert.Null(pet.FindNext(new("blink", 2)));   // bewegt sich nicht
        Assert.Null(pet.FindNext(new("blink", 3)));   // was danach kommt, gehört zu einer anderen Folge
        Assert.Null(pet.FindNext(new("lie", 1)));

        Assert.Equal(new PetFrame("sit", 1), pet.FindPrevious(new("sit", 2)));
        Assert.Equal(new PetFrame("sit", 3), pet.FindPrevious(new("sit", 1)));
        Assert.Equal(new PetFrame("blink", 1), pet.FindPrevious(new("blink", 2)));
        Assert.Null(pet.FindPrevious(new("blink", 3)));   // davor stand es still
        Assert.Null(pet.FindPrevious(new("blink", 1)));
        Assert.Null(pet.FindPrevious(new("lie", 1)));
    }

    [Fact]
    public void MotionPath_LiesBesideThePicture() =>
        Assert.Equal(Path.Combine("p", "sit", "0007-motion.png"), PetManifest.MotionPath("p", new PetFrame("sit", 7)));

    [Fact]
    public void FramePath_UsesFourDigits() =>
        Assert.Equal(Path.Combine("p", "sit", "0007.png"), PetManifest.FramePath("p", new PetFrame("sit", 7)));

    [Fact]
    public void Place_PutsThePawsOnTheLine_ForAnyRenderSize()
    {
        PetClip sit = new("sit", 48, true, null, "sit", "sit");
        var twice = new PetManifest(12, 880, 760, 723, 600, [sit]);
        var once = new PetManifest(12, 440, 380, 362, 300, [sit]);
        Assert.Equal(new PetBox(1384, 158.5, 440, 380), twice.Place(rightEdge: 1824, pawLineY: 520, shownHeight: 300));
        Assert.Equal(new PetBox(1384, 158, 440, 380), once.Place(1824, 520, 300));
    }

    private static string Problem(string folder) =>
        PetManifest.TryLoad(folder, "evening", out string problem) is null ? problem : "geladen";

    private static string? Preload(string folder, PetFrame frame) => PetManifest.TryLoad(folder, "evening", out _)!.Preload([frame]);

    /// <summary>So sieht eine Datei nach einem abgebrochenen Kopieren aus.</summary>
    private static void CutOff(params string[] path)
    {
        string file = Path.Combine(path);
        File.WriteAllBytes(file, File.ReadAllBytes(file)[..40]);
    }

    /// <summary>Schreibt einen vollständigen Ordner; spoil ersetzt vorher ein Feld (clip "" = oberste Ebene).</summary>
    private string WritePet((string Clip, string Field, string Json)? spoil = null)
    {
        string pet = Path.Combine(_dir, "pet");
        Directory.CreateDirectory(pet);
        var root = JsonNode.Parse(Agreed)!;
        foreach (var clip in root["clips"]!.AsArray())
            WriteFrames(pet, (string)clip!["name"]!, (int)clip["frames"]!);
        if (spoil is var (name, field, json))
        {
            (name.Length == 0 ? root : Clip(root, name))[field] = JsonNode.Parse(json);
        }
        File.WriteAllText(Path.Combine(pet, "pet.json"), root.ToJsonString());
        return pet;
    }

    /// <summary>Wie WritePet, aber je Aussehen ein Ordner und zu einer Folge auch, woher das Licht kommt.</summary>
    private string WriteLooks((string Clip, string Field, string Json)? spoil = null)
    {
        string pet = Path.Combine(_dir, "pet");
        Directory.CreateDirectory(pet);
        var root = JsonNode.Parse(Agreed)!;
        root["looks"] = new JsonArray("evening", "day");
        root["light"] = JsonNode.Parse("{ \"width\": 260, \"height\": 280 }");
        foreach (string look in new[] { "evening", "day" })
        {
            foreach (var clip in root["clips"]!.AsArray())
                WriteFrames(Path.Combine(pet, look), (string)clip!["name"]!, (int)clip["frames"]!);
            for (int number = 1; number <= 8; number++)
                File.WriteAllBytes(Path.Combine(pet, look, "blink", $"{number:D4}-light.png"), FakePng(260, 280));
        }
        Clip(root, "blink")["lit"] = true;
        if (spoil is var (name, field, json)) (name.Length == 0 ? root : Clip(root, name))[field] = JsonNode.Parse(json);
        File.WriteAllText(Path.Combine(pet, "pet.json"), root.ToJsonString());
        return pet;
    }

    /// <summary>Wie WritePet, dazu zu einer Folge die Karten, wohin sich jede Stelle bis zum nächsten Bild bewegt.</summary>
    private string WriteMotion((string Clip, string Field, string Json)? spoil = null)
    {
        string pet = WritePet(), file = Path.Combine(pet, "pet.json");
        var root = JsonNode.Parse(File.ReadAllText(file))!;
        root["motion"] = JsonNode.Parse("{ \"width\": 130, \"height\": 140 }");
        Clip(root, "blink")["motion"] = JsonNode.Parse("[1.5, 0, 2, 3, 4, 5, 6, 0]");
        foreach (int number in new[] { 1, 3, 4, 5, 6, 7 })
            File.WriteAllBytes(Path.Combine(pet, "blink", $"{number:D4}-motion.png"), FakePng(130, 140));
        if (spoil is var (name, field, json)) (name.Length == 0 ? root : Clip(root, name))[field] = JsonNode.Parse(json);
        File.WriteAllText(file, root.ToJsonString());
        return pet;
    }

    private static JsonNode Clip(JsonNode root, string name) =>
        root["clips"]!.AsArray().First(clip => (string)clip!["name"]! == name)!;

    /// <summary>Wie WritePet, dazu ein Ball und eine Folge, in der es ihm nachläuft.</summary>
    private string WriteTrip((string Clip, string Field, string Json)? spoil = null)
    {
        string pet = WritePet(), file = Path.Combine(pet, "pet.json");
        var root = JsonNode.Parse(File.ReadAllText(file))!;
        root["ball"] = JsonNode.Parse("{ \"frames\": 24, \"size\": 72 }");
        root["clips"]!.AsArray().Add(JsonNode.Parse("""
            { "name": "fetch", "frames": 3, "loop": false, "hold": null, "start": "sit", "end": "sit",
              "x": [0, -40, 0], "ball": [[-352, 600, 1], [-385, 681, 24], null] }
            """));
        WriteFrames(pet, "fetch", 3);
        WriteFrames(pet, "ball_frames", 24, 72, 72);
        if (spoil is var (name, field, json))
        {
            (name.Length == 0 ? root : Clip(root, name))[field] = JsonNode.Parse(json);
        }
        File.WriteAllText(file, root.ToJsonString());
        return pet;
    }

    private static void WriteFrames(string pet, string clip, int frames, int width = 1040, int height = 760)
    {
        Directory.CreateDirectory(Path.Combine(pet, clip));
        byte[] png = FakePng(width, height);
        for (int number = 1; number <= frames; number++)
            File.WriteAllBytes(Path.Combine(pet, clip, $"{number:D4}.png"), png);
    }

    /// <summary>Kleinstes PNG-Gerüst: Signatur, Kopf mit Breite und Höhe, Ende. Bilddaten braucht die Prüfung nicht.</summary>
    private static byte[] FakePng(int width, int height)
    {
        byte[] png = new byte[45];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(png, 0);
        BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(8), 13);
        "IHDR"u8.CopyTo(png.AsSpan(12));
        BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(16), width);
        BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(20), height);
        png[24] = 8;
        png[25] = 6;
        new byte[] { 0, 0, 0, 0, 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82 }.CopyTo(png, 33);
        return png;
    }
}
