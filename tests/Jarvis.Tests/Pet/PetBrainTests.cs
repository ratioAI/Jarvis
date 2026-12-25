using Jarvis.Core.Pet;
using Jarvis.Core.Settings;

namespace Jarvis.Tests.Pet;

public sealed class PetBrainTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 19, 20, 0, 0, TimeSpan.FromHours(1));
    private static readonly PetSituation Home = new(IsHomeShown: true, IsConsoleInFront: true, IsScreenBlank: false);
    private static readonly PetSituation Black = Home with { IsScreenBlank = true, IsConsoleInFront = false };
    /// <summary>So lange ist eine Meldung zu sehen: 3 s und 250 ms Ausblenden.</summary>
    private static readonly TimeSpan Toast = TimeSpan.FromMilliseconds(3250);

    [Fact]
    public void Sit_PlaysFromTheFirstFrame_AndKnowsWhatComesNext()
    {
        var brain = new PetBrain(Calm(), new PowerSettings(), () => 0, T0);
        Assert.Equal(new PetPicture(new("sit", 1), null, 1), brain.Advance(T0, Home));
        Assert.Equal(new PetFrame("sit", 13), Frame(Run(brain, 0, 1_000)));
        Assert.Equal(new PetFrame("sit", 47), Frame(Run(brain, 1_000, 3_880)));
        Assert.Equal(new PetFrame[] { new("sit", 48), new("sit", 1), new("sit", 2) }, brain.Upcoming(3));
    }

    [Fact]
    public void TakeOver_GoesOnInThePoseTheOpeningEndedIn()
    {
        var brain = new PetBrain(Full(), new PowerSettings(), () => 0, T0);
        brain.TakeOver("lie");

        Assert.Equal(new PetFrame("lie", 1), Frame(brain.Advance(T0, Home)));
        Assert.Equal("sit_up", Clip(Run(brain, 0, (long)PetBrain.MinLying.TotalMilliseconds + 1_000)));
    }

    [Fact]
    public void TakeOver_PoseWithoutALoop_Sits()
    {
        var brain = new PetBrain(Calm(), new PowerSettings(), () => 0, T0);
        brain.TakeOver("lie");

        Assert.Equal("sit", Clip(brain.Advance(T0, Home)));
    }

    [Fact]
    public void Fidget_StartsAtTheLoopSeam_AndReturnsToSit()
    {
        // Zufall 0: eine ruhige Schleife, dann blink.
        var brain = Started(Full());
        Assert.Equal(new PetFrame("sit", 48), Frame(Run(brain, 0, 3_960)));
        Assert.Equal(new PetPicture(new("blink", 1), null, 1), Run(brain, 3_960, 4_000));
        Assert.Equal("sit", Clip(Run(brain, 4_000, 4_680)));
    }

    [Fact]
    public void Fidget_NeverPicksAClipTheManifestLacks()
    {
        Assert.Equal("slow_blink", Clip(Run(Started(Only("sit", "slow_blink", "tail_twitch")), 0, 4_000)));
        var alone = Started(Only("sit"));
        for (long ms = 0; ms < 120_000; ms += 5_000)
        {
            alone.Input(At(ms));
            alone.ToastShown(At(ms), Toast);
            Assert.Equal("sit", Clip(Run(alone, ms, ms + 5_000)));
        }
    }

    [Fact]
    public void Gaze_HoldsEyeContactForTwoToFourSeconds()
    {
        // Zufall 0: Blickkontakt nach einer Schleife, gehalten für die kürzeste Dauer von 2 s.
        var brain = Started(Only("sit", "look_at_you"));
        Assert.Equal(new PetFrame("look_at_you", 7), Frame(Run(brain, 0, 4_520)));
        Assert.Equal(new PetFrame("look_at_you", 7), Frame(Run(brain, 4_520, 6_480)));
        Assert.Equal(new PetFrame("look_at_you", 8), Frame(Run(brain, 6_480, 6_520)));
        Assert.Equal("sit", Clip(Run(brain, 6_520, 7_000)));
    }

    [Fact]
    public void Advance_BetweenTwoPictures_SaysWhereItMovesAndHowFarItIs()
    {
        var brain = new PetBrain(Moving("sit"), new PowerSettings(), () => 0, T0);
        Assert.Equal((new PetFrame("sit", 2), 0.0), Way(brain.Advance(T0, Home)));
        var (next, progress) = Way(brain.Advance(T0.AddMilliseconds(100), Home));   // Bild 2 läuft von 83 bis 167 ms
        Assert.Equal(new PetFrame("sit", 3), next);
        Assert.Equal(0.2, progress, 0.001);
    }

    [Fact]
    public void Advance_AtTheEndOfALoop_MovesOnToItsFirstPicture()
    {
        var brain = Started(Moving("sit"));
        Assert.Equal(new PetFrame("sit", 1), Way(Run(brain, 0, 3_960)).Next);
    }

    [Fact]
    public void Advance_WhileItHoldsItsGaze_DoesNotMove()
    {
        var brain = Started(Moving("sit", "look_at_you"));
        Assert.Equal((null, 0.0), Way(Run(brain, 0, 5_000)));
        var picture = Run(brain, 5_000, 6_520);
        Assert.Equal((new PetFrame("look_at_you", 8), new PetFrame("look_at_you", 9)), (Frame(picture), Way(picture).Next));
    }

    [Fact]
    public void Interrupt_BlendsInEvenly()
    {
        var brain = Started(Full());
        Run(brain, 0, 4_200);
        brain.ToastShown(At(4_200), Toast);
        Assert.Equal(0, brain.Advance(At(4_240), Home)!.Value.Mix, 0.001);
        Assert.Equal(0.4, brain.Advance(At(4_340), Home)!.Value.Mix, 0.001);   // drei Bilder dauern 250 ms
        Assert.Equal(0.8, brain.Advance(At(4_440), Home)!.Value.Mix, 0.001);
        Assert.Null(Under(brain.Advance(At(4_500), Home)));
    }

    [Fact]
    public void Toast_LooksUpWithinHalfASecond_EvenMidFidget()
    {
        var brain = Started(Full());
        Run(brain, 0, 4_200);                                                // blinzelt gerade
        brain.ToastShown(At(4_200), Toast);
        var first = brain.Advance(At(4_240), Home);
        Assert.Equal((new PetFrame("look_up", 1), "blink"), (Frame(first), Under(first)));
        var later = Run(brain, 4_240, 4_700);
        Assert.Equal("look_up", Clip(later));
        Assert.Null(Under(later));
    }

    [Fact]
    public void Toast_HoldsOnTheHoldFrame_UntilTheLastToastIsGone()
    {
        var brain = Started(Calm());
        Run(brain, 0, 1_000);
        brain.ToastShown(At(1_000), Toast);                                  // steht bis 4,25 s
        Assert.Equal(new PetFrame("look_up", 7), Frame(Run(brain, 1_000, 3_000)));
        brain.ToastShown(At(3_000), Toast);                                  // die zweite steht bis 6,25 s
        Assert.Equal(new PetFrame("look_up", 7), Frame(Run(brain, 3_000, 6_200)));
        Assert.Equal(new PetFrame("look_up", 9), Frame(Run(brain, 6_200, 6_400)));
        Assert.Equal("sit", Clip(Run(brain, 6_400, 6_800)));
    }

    [Fact]
    public void Input_AfterAPause_TurnsTheHead_ButNotOnEveryPress()
    {
        var brain = Started(Calm());
        Run(brain, 0, 25_000);
        brain.Input(At(25_000));
        var turn = brain.Advance(At(25_040), Home);
        Assert.Equal((new PetFrame("turn_left", 1), "sit"), (Frame(turn), Under(turn)));   // Zufall 0 = links
        Run(brain, 25_040, 28_000);                                          // 30 Bilder = 2,5 s, sitzt wieder
        brain.Input(At(28_000));
        brain.Input(At(28_100));                                             // Tastenwiederholung
        Assert.Equal("sit", Clip(Run(brain, 28_000, 28_520)));
    }

    [Theory]
    [InlineData(15, 840)]
    [InlineData(5, 240)]
    [InlineData(1, 32)]
    [InlineData(0, 600)]
    public void Idle_FallsAsleepBeforeTheScreenBlanks(int idleMinutes, int sleepyAtSeconds)
    {
        var brain = Started(Restful(), idleMinutes: idleMinutes);
        long at = sleepyAtSeconds * 1000L;
        Assert.DoesNotContain("fall_asleep", Clips(brain, 0, at - 1_000));
        // Hinlegen und eine Weile liegen gehen voraus; bis das Bild ausgeht, schläft es.
        Assert.StartsWith("sleep", Clip(Run(brain, at - 1_000, at + 28_000)));
    }

    [Theory]
    [InlineData(0, new[] { "sit", "lie_down", "lie", "fall_asleep", "sleep" })]
    [InlineData(0.6, new[] { "sit", "lie_down", "lie", "flop_over", "side_up", "settle_side", "side" })]
    public void Sleep_OnTheBellyOrOnTheSide_ByChance(double random, string[] way)
    {
        var brain = Started(Restful(), random, idleMinutes: 1);
        Assert.Equal(way, Clips(brain, 0, 90_000).Take(way.Length));
    }

    [Fact]
    public void Side_LiesDownSlowlyOrFlops_ByChance()
    {
        // Ohne den Schlaf auf dem Bauch bleibt die Seite; Zufall 0 legt sich langsam hin.
        Assert.Contains("roll_over", Clips(Started(Without("sleep"), idleMinutes: 1), 0, 60_000));
        Assert.Contains("flop_over", Clips(Started(Without("sleep"), 0.6, idleMinutes: 1), 0, 60_000));
    }

    [Fact]
    public void Rest_LiesDownAwakeAndSitsUpAgain_WhileSomebodyIsThere()
    {
        var brain = Started(Restful());
        var seen = new List<string>();
        for (long ms = 0; ms < 180_000; ms += 10_000)
        {
            brain.Input(At(ms));
            foreach (string clip in Clips(brain, ms, ms + 10_000))
                if (seen.LastOrDefault() != clip && !clip.StartsWith("turn", StringComparison.Ordinal)) seen.Add(clip);
        }
        Assert.Equal(["sit", "lie_down", "lie", "sit_up", "sit"], seen.Take(5));
    }

    [Fact]
    public void Rest_SitsMuchLongerThanItLiesAwake()
    {
        // Wach auf den Pfoten gibt es nur eine kurze Schleife; im Sitzen passiert mehr.
        var brain = Started(Full(), 0.5);
        int sitting = 0, lying = 0;
        for (long ms = 0; ms < 1_800_000; ms += 40)
        {
            if (ms % 60_000 == 0) brain.Input(At(ms));
            string pose = Full().Find(Clip(brain.Advance(At(ms), Home)))!.End;
            if (pose == "sit") sitting++;
            else if (pose == "lie") lying++;
        }
        Assert.InRange((double)sitting / lying, 2, 4);
    }

    [Theory]
    [InlineData(0, "sleep", "startle_lying")]
    [InlineData(0.6, "side", "startle_side")]
    public void Sleep_InputWhileThePictureIsOn_StartlesAtOnce(double random, string bed, string startle)
    {
        var brain = Started(Restful(), random, idleMinutes: 1);
        Assert.StartsWith(bed, Clip(Run(brain, 0, 90_000)));
        brain.Input(At(90_000));
        var picture = brain.Advance(At(90_040), Home);
        Assert.Equal((new PetFrame(startle, 1), bed), (Frame(picture), Under(picture)?.Replace("_ear", "")));
    }

    [Theory]
    [InlineData(0, new[] { "startle_lying", "lie", "sit_up", "sit" })]
    [InlineData(0.6, new[] { "startle_side", "side_up", "settle_side", "side" })]
    public void Startle_EndsSittingOrAsleepAgain_ByChance(double random, string[] way)
    {
        var brain = Started(Restful(), random, idleMinutes: 1);
        Run(brain, 0, 90_000);
        brain.Input(At(90_000));
        Assert.Equal(way, Clips(brain, 90_000, 115_000).Take(way.Length));
    }

    [Fact]
    public void Startle_WhoeverKeepsPressing_GetsItUp()
    {
        var brain = Started(Restful(), 0.6, idleMinutes: 1);
        Run(brain, 0, 90_000);
        brain.Input(At(90_000));
        Run(brain, 90_000, 92_000);
        brain.Input(At(92_000));                                             // noch wach auf der Seite
        Assert.Equal(["startle_side", "side_up", "rise_side", "lie", "sit_up"], Clips(brain, 92_000, 120_000).Take(5));
    }

    [Fact]
    public void Sleep_ToastWakesItCalmly()
    {
        var brain = Started(Restful(), idleMinutes: 1);
        Run(brain, 0, 58_000);
        brain.ToastShown(At(58_000), Toast);
        var clips = Clips(brain, 58_000, 80_000).Where(clip => clip is not ("sleep" or "sleep_ear")).ToList();
        Assert.Equal(["wake", "lie", "sit_up"], clips.Take(3));
    }

    [Fact]
    public void Sleep_ToastEndsTheRestAfterTheCurrentBreath()
    {
        // Zufall 0,6 plant zwei Atemzüge bis zur nächsten Bewegung; auf den zweiten wartet die Meldung nicht.
        var brain = Started(Without("side"), 0.6, idleMinutes: 1);
        long at = 0;
        while (Clip(brain.Advance(At(at), Home)) != "sleep") at += 40;
        brain.ToastShown(At(at), Toast);
        Assert.Equal(["sleep", "wake"], Clips(brain, at, at + 4_000));
    }

    [Fact]
    public void Sleep_EarsTwitch_AndAfterSomeMinutesItWakesByItself()
    {
        var clips = Clips(Started(Restful(), idleMinutes: 0), 0, 1_000_000);
        Assert.Contains("sleep_ear", clips);
        int woke = clips.IndexOf("wake");
        Assert.True(woke > clips.IndexOf("sleep"));
        Assert.Equal(["wake", "lie", "sit_up", "sit"], clips.Skip(woke).Take(4));
    }

    [Fact]
    public void Blank_SwallowedWakePress_StartlesOnlyWhenThePictureIsBack()
    {
        var brain = Started(Restful());
        Run(brain, 0, 895_000);
        Assert.Null(Run(brain, 895_000, 1_200_000, Black));
        brain.Input(At(1_200_000));                                          // weckt den Bildschirm und wird verschluckt
        Assert.Equal(new PetFrame("sleep", 1), Frame(brain.Advance(At(1_200_040), Home)));
        Assert.Equal("sleep", Clip(Run(brain, 1_200_040, 1_203_000)));
        Assert.Equal("startle_lying", Clip(Run(brain, 1_203_000, 1_203_200)));
    }

    [Fact]
    public void Blank_InputDuringTheWakeDelay_DoesNotStartleEarlier()
    {
        var brain = Started(Restful());
        Run(brain, 0, 895_000);
        Assert.Null(Run(brain, 895_000, 1_200_000, Black));
        Assert.Equal(new PetFrame("sleep", 1), Frame(brain.Advance(At(1_200_040), Home)));
        Run(brain, 1_200_040, 1_201_000);
        brain.Input(At(1_201_000));                                          // der Fernseher zeigt noch kein Bild
        Assert.Equal("sleep", Clip(Run(brain, 1_201_000, 1_203_000)));
        Assert.Equal("startle_lying", Clip(Run(brain, 1_203_000, 1_203_200)));
    }

    [Theory]
    [InlineData(true, 0, "sleep", "startle_lying")]
    [InlineData(true, 0.6, "side", "startle_side")]
    [InlineData(false, 0, "sit", "sit")]                                     // kann es nicht schlafen, kommt es sitzend zurück
    public void Blank_ByHandWhileAwake_ComesBackAsleep(bool canSleep, double random, string back, string threeSecondsLater)
    {
        var brain = Started(canSleep ? Restful() : Only("sit", "look_up"), random);
        Run(brain, 0, 10_000);
        Assert.Null(Run(brain, 10_000, 60_000, Black));
        Assert.Equal(new PetFrame(back, 1), Frame(brain.Advance(At(60_040), Home)));
        Assert.Equal(threeSecondsLater, Clip(Run(brain, 60_040, 63_200)));
    }

    [Fact]
    public void Sleep_AllFiveBeds_EquallyOften()
    {
        // Drei Tage ohne Eingabe: Es schläft ein, wacht nach einigen Minuten auf und legt sich wieder hin.
        var clips = Clips(new PetBrain(Everything(), new PowerSettings { IdleMinutes = 0 }, new Random(3).NextDouble, T0), 0, 260_000_000, 80);
        string[] ways = ["fall_asleep", "tuck_paws", "curl_up", "settle_side", "roll_back"];
        var counts = ways.Select(way => clips.Count(clip => clip == way)).ToList();
        Assert.True(counts.Sum() > 200, string.Join(", ", counts));
        Assert.All(counts, count => Assert.InRange((double)count / counts.Sum(), 0.12, 0.28));
    }

    [Theory]
    [InlineData(0.3, new[] { "sit", "lie_down", "lie", "tuck_paws", "loaf" })]
    [InlineData(0.5, new[] { "sit", "stand_up", "circle", "lower", "lie", "curl_up", "curl" })]
    [InlineData(0.9, new[] { "sit", "stand_up", "circle", "lower", "lie", "flop_over", "side_up", "roll_back", "back" })]
    public void Sleep_LiesDownKneadingOrTurning_ByChance(double random, string[] way) =>
        Assert.Equal(way, Clips(Started(Resting(), random, idleMinutes: 1), 0, 120_000).Take(way.Length));

    [Theory]
    [InlineData(0.3, "loaf", "startle_loaf", new[] { "lie" })]
    [InlineData(0.5, "curl", "startle_curl", new[] { "lie" })]
    [InlineData(0.9, "back", "startle_back", new[] { "side_up", "roll_back", "back" })]   // horcht nur und rollt zurück
    public void Startle_InEveryBed_LeadsBackToWhereItCameFrom(double random, string bed, string startle, string[] after)
    {
        var brain = Started(Resting(), random, idleMinutes: 1);
        long at = UntilClip(brain, 0, bed);
        brain.Input(At(at));
        Assert.Equal([startle, .. after], Clips(brain, at, at + 30_000).Take(after.Length + 1));
    }

    [Fact]
    public void Wake_SometimesStretches_InHisOrder()
    {
        // Zufall 0: Es legt sich tretelnd hin, schläft auf den Pfoten und streckt sich nach dem Aufwachen.
        var brain = Started(Resting(), idleMinutes: 0);
        long at = UntilClip(brain, 0, "wake");
        Assert.Equal(["wake", "stretch_lie", "sit_up", "stand_up", "arch", "bow", "sit_down", "sit"],
            Clips(brain, at - 40, at + 40_000).Where(clip => clip != "lie").Take(8));

        var other = Started(Resting(), 0.6, idleMinutes: 0);
        at = UntilClip(other, 0, "wake_side");
        Assert.DoesNotContain("stretch_lie", Clips(other, at, at + 40_000));
    }

    [Fact]
    public void Outing_NowAndThenItStrollsOrChasesTheBall_AndSitsAWhileAfterwards()
    {
        var brain = new PetBrain(Everything(), new PowerSettings(), new Random(5).NextDouble, T0);
        var seen = new List<string>();
        for (long ms = 0; ms < 36_000_000; ms += 60_000)                      // zehn Stunden, in denen jemand da ist
        {
            brain.Input(At(ms));
            seen.AddRange(Clips(brain, ms, ms + 60_000));
        }
        int strolls = seen.Count(clip => clip == "stroll"), balls = seen.Count(clip => clip == "ball");
        Assert.InRange(strolls + balls, 20, 140);
        Assert.InRange((double)balls / (strolls + balls), 0.3, 0.7);
        Assert.Contains("ball_lie", seen);
        for (int i = 0; i < seen.Count - 1; i++)
        {
            if (seen[i] is "stroll" or "ball" && seen[i + 1] != seen[i]) Assert.Equal("sit", seen[i + 1]);
        }
    }

    [Fact]
    public void Outing_IsNotCutOffByAToast()
    {
        var brain = Started(Only("sit", "look_up", "stroll"));
        long at = UntilClip(brain, 0, "stroll");
        brain.ToastShown(At(at + 1_000), TimeSpan.FromSeconds(30));
        Assert.Equal(["stroll", "look_up"], Clips(brain, at, at + 25_000));
    }

    [Fact]
    public void Outing_DoesNotStartShortlyBeforeItGetsSleepy()
    {
        // Müde wird es nach 240 s. Zufall 0 will nach 90 s los und dann immer wieder.
        var clips = new List<(long At, string Clip)>();
        var brain = Started(Only("sit", "stroll", "lie_down", "lie", "sit_up", "fall_asleep", "sleep", "wake"), idleMinutes: 5);
        for (long ms = 40; ms < 300_000; ms += 40)
        {
            string clip = Clip(brain.Advance(At(ms), Home));
            if (clips.Count == 0 || clips[^1].Clip != clip) clips.Add((ms, clip));
        }
        Assert.Contains(clips, entry => entry.Clip == "stroll");
        Assert.All(clips.Where(entry => entry.Clip == "stroll"), entry => Assert.InRange(entry.At, 90_000, 210_000));
    }

    [Fact]
    public void Upcoming_KnowsTheNextMoveOfASequence()
    {
        var brain = Started(Resting(), 0.5, idleMinutes: 1);
        long at = UntilClip(brain, 0, "stand_up");
        Run(brain, at, at + 2_160);                                          // Bild 26 von 27
        Assert.Equal(new PetFrame[] { new("stand_up", 27), new("circle", 1), new("circle", 2) }, brain.Upcoming(3));
    }

    [Fact]
    public void Away_WhileStanding_SitsDownOnReturn()
    {
        var brain = Started(Resting(), 0.5, idleMinutes: 1);
        long at = UntilClip(brain, 0, "circle");
        Assert.Null(brain.Advance(At(at + 40), Home with { IsConsoleInFront = false }));
        Assert.Equal(["stand", "sit_down", "sit"], Clips(brain, at + 3_600_000, at + 3_620_000).Take(3));
    }

    /// <summary>Fehlt eine Folge, bleibt das Haustier nie in einer Haltung hängen und wählt nie, was es nicht gibt.</summary>
    [Fact]
    public void AnyClipMissing_ItStillPlaysOnlyWhatFits()
    {
        foreach (string missing in Everything().Clips.Select(clip => clip.Name).Where(name => name != "sit"))
        {
            var dice = new Random(7);
            var brain = new PetBrain(Without(missing, Everything()), new PowerSettings { IdleMinutes = 1 }, dice.NextDouble, T0);
            string pose = "sit";
            string? last = null;
            for (long ms = 0; ms < 400_000; ms += 40)
            {
                if (ms % 37_000 == 0) brain.Input(At(ms));
                if (ms % 91_000 == 0) brain.ToastShown(At(ms), Toast);
                var frame = Frame(brain.Advance(At(ms), Home));
                if (frame.Clip == last) continue;
                var clip = Everything().Find(frame.Clip)!;
                Assert.NotEqual(missing, clip.Name);
                Assert.True(clip.Start == pose, $"ohne {missing}: {last} endet in {pose}, {clip.Name} beginnt in {clip.Start}");
                (pose, last) = (clip.End, clip.Name);
            }
        }
    }

    [Theory]
    [InlineData(false, true)]                                                // eine andere Seite
    [InlineData(true, false)]                                                // ein Spiel oder Streaming liegt davor
    public void Away_ShowsNothing_AndDoesNotCountAsIdle(bool isHomeShown, bool isConsoleInFront)
    {
        var away = new PetSituation(isHomeShown, isConsoleInFront, IsScreenBlank: false);
        var brain = Started(Restful());
        Run(brain, 0, 10_000);
        Assert.Null(brain.Advance(At(10_040), away));
        Assert.Empty(brain.Upcoming(6));
        Assert.Null(brain.Advance(At(7_200_000), away));                     // zwei Stunden später
        Assert.Equal(new PetFrame("sit", 1), Frame(brain.Advance(At(7_200_040), Home)));
        Assert.DoesNotContain("fall_asleep", Clips(brain, 7_200_040, 8_030_040));   // 13:50 danach noch wach
    }

    [Fact]
    public void Clock_JumpOrStall_RestartsTheLoop()
    {
        var brain = Started(Calm());
        Run(brain, 0, 1_000);
        Assert.Equal(new PetFrame("sit", 1), Frame(brain.Advance(At(3_600_000), Home)));   // Oberfläche hing oder Uhr sprang vor
        Assert.Equal(new PetFrame("sit", 1), Frame(brain.Advance(At(1_800_000), Home)));   // Uhr zurückgestellt
        Assert.Equal(new PetFrame("sit", 13), Frame(Run(brain, 1_800_000, 1_801_000)));
    }

    [Fact]
    public void Stroke_Sitting_EnjoysItUntilTheStrokingEnds()
    {
        var brain = Started(Petted());
        Run(brain, 0, 1_000);
        Assert.True(brain.CanBeStroked);
        brain.Input(At(1_000));
        brain.Stroke(At(1_000));

        Assert.Equal(new PetFrame("pet_begin", 1), Frame(brain.Advance(At(1_040), Home)));
        Assert.True(brain.IsPurring);
        // Hinein, eine Schleife von vier Sekunden, hinaus; dann sitzt es wieder und schnurrt nicht mehr.
        Assert.Equal(["pet_begin", "petted", "pet_end", "sit"], Clips(brain, 1_040, 9_000));
        Assert.False(brain.IsPurring);
    }

    [Fact]
    public void Stroke_Again_GoesOnEnjoying()
    {
        var brain = Started(Petted());
        brain.Stroke(At(0));
        Run(brain, 0, 4_000);
        brain.Stroke(At(4_000));
        Assert.Equal("petted", Clip(Run(brain, 4_000, 9_200)));
        Assert.Equal(["petted", "pet_end", "sit"], Clips(brain, 9_200, 13_000));
    }

    [Fact]
    public void Stroke_LyingAwake_StaysLyingAfterwards()
    {
        var brain = new PetBrain(Petted(), new PowerSettings(), () => 0, T0);
        brain.TakeOver("lie");
        brain.Advance(T0, Home);
        brain.Stroke(At(0));
        Assert.Equal(["pet_begin_lie", "petted_lie", "pet_end_lie", "lie"], Clips(brain, 0, 9_000));
    }

    [Theory]
    [InlineData("sleep", 0.0)]
    [InlineData("loaf", 0.2)]
    [InlineData("curl", 0.4)]
    [InlineData("side", 0.6)]
    [InlineData("back", 0.8)]
    public void Stroke_Asleep_SleepsOnAndPurrs(string pose, double pick)
    {
        var brain = AsleepIn(pose, pick, out long now);
        // Derselbe Druck meldet sich erst als Eingabe; davon schreckt es sonst auf.
        brain.Input(At(now));
        brain.Stroke(At(now));

        Assert.Equal("pet_" + pose, Clip(brain.Advance(At(now + 40), Home)));
        Assert.True(brain.IsPurring);
        // Auch danach wacht es nicht gleich auf.
        Assert.Equal(["pet_" + pose, pose], Clips(brain, now + 40, now + 40_000).Distinct().Where(name => !name.EndsWith("_ear")));
        Assert.False(brain.IsPurring);
    }

    [Fact]
    public void Stroke_ShortlyBeforeItWakes_LetsItSleepOn()
    {
        var brain = AsleepIn("sleep", 0, out long now);
        long almostAwake = now + (long)PetBrain.MinNap.TotalMilliseconds - 2_000;
        Run(brain, now, almostAwake);
        brain.Stroke(At(almostAwake));
        Assert.DoesNotContain("wake", Clips(brain, almostAwake, almostAwake + 50_000));
    }

    [Fact]
    public void Input_WhileStrokedAsleep_DoesNotStartle()
    {
        var brain = AsleepIn("sleep", 0, out long now);
        brain.Stroke(At(now));
        Run(brain, now, now + 1_000);
        brain.Input(At(now + 1_000));
        Assert.Equal("pet_sleep", Clip(Run(brain, now + 1_000, now + 2_000)));
    }

    [Fact]
    public void Stroke_OnAWalk_PurrsAtOnceAndEnjoysItBackInItsPlace()
    {
        var brain = Started(Petted());
        long walk = UntilClip(brain, 0, "stroll");
        brain.Stroke(At(walk));
        Assert.Equal("stroll", Clip(brain.Advance(At(walk + 40), Home)));
        Assert.True(brain.IsPurring);

        long back = UntilClip(brain, walk, "pet_begin");
        Assert.InRange(back - walk, 1_000, 30_000);
        Assert.True(brain.IsPurring);
        Assert.Equal("petted", Clip(Run(brain, back, back + 4_000)));
    }

    [Fact]
    public void Stroke_WhileItCalmsDown_StartsOverAfterwards()
    {
        var brain = Started(Petted());
        brain.Stroke(At(0));
        long end = UntilClip(brain, 0, "pet_end");
        brain.Stroke(At(end));
        Assert.True(brain.IsPurring);
        Assert.Equal(["pet_end", "sit", "pet_begin", "petted"], Clips(brain, end - 40, end + 5_000));
    }

    [Fact]
    public void Stroke_ThenLeavingTheHomeScreen_EndsIt()
    {
        var brain = Started(Petted());
        brain.Stroke(At(0));
        Run(brain, 0, 3_000);
        Assert.Null(brain.Advance(At(3_040), Home with { IsHomeShown = false }));
        Assert.False(brain.IsPurring);
        Assert.Equal("sit", Clip(brain.Advance(At(3_080), Home)));
    }

    [Fact]
    public void Stroke_AnnouncesTheNextPictures()
    {
        var brain = Started(Petted());
        brain.Stroke(At(0));
        brain.Advance(At(40), Home);
        var upcoming = brain.Upcoming(70);
        Assert.Equal((new PetFrame("pet_begin", 2), new PetFrame("petted", 1), new PetFrame("pet_end", 1)), (upcoming[0], upcoming[15], upcoming[63]));
    }

    [Fact]
    public void Stroke_WithoutItsClips_DoesNothing()
    {
        var brain = Started(Calm());
        Assert.False(brain.CanBeStroked);
        brain.Stroke(At(0));
        Assert.Equal("sit", Clip(brain.Advance(At(40), Home)));
        Assert.False(brain.IsPurring);
    }

    private static DateTimeOffset At(long ms) => T0.AddMilliseconds(ms);

    /// <summary>Lässt es in einem bestimmten Bett einschlafen; <paramref name="pick"/> ist die Stelle auf der Liste der Schlafplätze.</summary>
    private static PetBrain AsleepIn(string pose, double pick, out long now)
    {
        var brain = new PetBrain(Petted(), new PowerSettings(), () => pick, T0);
        brain.Advance(T0, Home);
        now = UntilClip(brain, 0, pose);
        return brain;
    }

    /// <summary>Alles, dazu das Streicheln in jeder Haltung.</summary>
    private static PetManifest Petted() => new(12, 1040, 760, 723, 600,
    [
        .. Resting().Clips,
        new("stroll", 120, false, null, "sit", "sit") { Shift = [.. Enumerable.Repeat(0, 120)] },
        new("pet_begin", 16, false, null, "sit", "petted"),
        new("petted", 48, true, null, "petted", "petted"),
        new("pet_end", 24, false, null, "petted", "sit"),
        new("pet_begin_lie", 16, false, null, "lie", "petted_lie"),
        new("petted_lie", 48, true, null, "petted_lie", "petted_lie"),
        new("pet_end_lie", 24, false, null, "petted_lie", "lie"),
        new("pet_side_up", 46, false, null, "side_up", "side_up"),
        .. new[] { "sleep", "side", "back", "loaf", "curl" }.Select(pose => new PetClip("pet_" + pose, 44, false, null, pose, pose)),
    ]);

    private static PetManifest Full() => new(12, 1040, 760, 723, 600,
    [
        new("sit", 48, true, null, "sit", "sit"),
        new("blink", 8, false, null, "sit", "sit"),
        new("slow_blink", 20, false, null, "sit", "sit"),
        new("lick_nose", 18, false, null, "sit", "sit"),
        new("turn_right", 30, false, null, "sit", "sit"),
        new("turn_left", 30, false, null, "sit", "sit"),
        new("look_up", 12, false, 7, "sit", "sit"),
        new("look_at_you", 12, false, 7, "sit", "sit"),
        new("tail_twitch", 16, false, null, "sit", "sit"),
        new("lie_down", 112, false, null, "sit", "lie"),
        new("lie", 36, true, null, "lie", "lie"),
        new("sit_up", 32, false, null, "lie", "sit"),
        new("fall_asleep", 44, false, null, "lie", "sleep"),
        new("sleep", 44, true, null, "sleep", "sleep"),
        new("sleep_ear", 44, false, null, "sleep", "sleep"),
        new("wake", 30, false, null, "sleep", "lie"),
        new("startle_lying", 36, false, null, "sleep", "lie"),
        new("roll_over", 50, false, null, "lie", "side_up"),
        new("flop_over", 36, false, null, "lie", "side_up"),
        new("side_up", 36, true, null, "side_up", "side_up"),
        new("settle_side", 44, false, null, "side_up", "side"),
        new("side", 44, true, null, "side", "side"),
        new("side_ear", 44, false, null, "side", "side"),
        new("wake_side", 26, false, null, "side", "side_up"),
        new("startle_side", 36, false, null, "side", "side_up"),
        new("rise_side", 35, false, null, "side_up", "lie"),
    ]);

    /// <summary>Alle Folgen, auch die weiteren Schlafplätze und Wege.</summary>
    private static PetManifest Everything() => new(12, 1040, 760, 723, 600,
    [
        .. Full().Clips,
        new("tuck_paws", 30, false, null, "lie", "loaf"),
        new("loaf", 44, true, null, "loaf", "loaf"),
        new("loaf_ear", 44, false, null, "loaf", "loaf"),
        new("untuck_paws", 28, false, null, "loaf", "lie"),
        new("startle_loaf", 38, false, null, "loaf", "lie"),
        new("stretch_lie", 50, false, null, "lie", "lie"),
        new("curl_up", 44, false, null, "lie", "curl"),
        new("curl", 44, true, null, "curl", "curl"),
        new("curl_ear", 44, false, null, "curl", "curl"),
        new("uncurl", 38, false, null, "curl", "lie"),
        new("startle_curl", 50, false, null, "curl", "lie"),
        new("roll_back", 42, false, null, "side_up", "back"),
        new("back", 44, true, null, "back", "back"),
        new("back_ear", 44, false, null, "back", "back"),
        new("wake_back", 32, false, null, "back", "side_up"),
        new("startle_back", 36, false, null, "back", "side_up"),
        new("stand_up", 27, false, null, "sit", "stand"),
        new("sit_down", 27, false, null, "stand", "sit"),
        new("stand", 36, true, null, "stand", "stand"),
        new("arch", 40, false, null, "stand", "stand"),
        new("bow", 53, false, null, "stand", "stand"),
        new("circle", 67, false, null, "stand", "stand"),
        new("lower", 41, false, null, "stand", "lie"),
        new("stroll", 224, false, null, "sit", "sit") { Shift = new int[224] },
        new("ball", 268, false, null, "sit", "sit") { Shift = new int[268] },
        new("ball_lie", 100, false, null, "lie", "lie"),
    ]);

    private static PetManifest Only(params string[] names)
    {
        var all = Everything();
        return new PetManifest(all.Fps, all.Width, all.Height, all.FeetY, all.HeightPx,
            all.Clips.Where(clip => names.Contains(clip.Name)).ToList());
    }

    private static PetManifest Without(string name, PetManifest? from = null) =>
        Only((from ?? Full()).Clips.Select(clip => clip.Name).Where(other => other != name).ToArray());

    /// <summary>Nur im Sitzen und ohne kleine Bewegungen: Keine zufällige Folge verschiebt die Zeitpunkte der Tests.</summary>
    private static PetManifest Calm() => Only("sit", "turn_left", "turn_right", "look_up");

    /// <summary>Mit allen Haltungen, aber ohne die kleinen Bewegungen im Sitzen.</summary>
    private static PetManifest Restful()
    {
        string[] fidgets = ["blink", "slow_blink", "lick_nose", "look_at_you", "tail_twitch"];
        return Only(Full().Clips.Select(clip => clip.Name).Except(fidgets).ToArray());
    }

    /// <summary>Wie Restful mit allen Schlafplätzen und dem Stehen, aber ohne Ausflüge und ohne Ball.</summary>
    private static PetManifest Resting()
    {
        string[] others = ["blink", "slow_blink", "lick_nose", "look_at_you", "tail_twitch", "stroll", "ball", "ball_lie"];
        return Only(Everything().Clips.Select(clip => clip.Name).Except(others).ToArray());
    }

    private static PetBrain Started(PetManifest manifest, double random = 0, int idleMinutes = 15)
    {
        var brain = new PetBrain(manifest, new PowerSettings { IdleMinutes = idleMinutes }, () => random, T0);
        brain.Advance(T0, Home);
        return brain;
    }

    /// <summary>Ruft Advance alle 40 ms nach fromMs bis einschließlich toMs und gibt das letzte Ergebnis zurück.</summary>
    private static PetPicture? Run(PetBrain brain, long fromMs, long toMs, PetSituation? situation = null)
    {
        PetPicture? last = null;
        for (long ms = fromMs + 40; ms <= toMs; ms += 40)
            last = brain.Advance(At(ms), situation ?? Home);
        return last;
    }

    /// <summary>Läuft weiter, bis eine der Folgen beginnt, und sagt, wann das war.</summary>
    private static long UntilClip(PetBrain brain, long fromMs, params string[] names)
    {
        for (long ms = fromMs + 40; ms < fromMs + 3_600_000; ms += 40)
        {
            if (names.Contains(Clip(brain.Advance(At(ms), Home)))) return ms;
        }
        throw new InvalidOperationException(string.Join(" oder ", names) + " kam eine Stunde lang nicht vor.");
    }

    /// <summary>Wie Run, gibt aber die Folgen in der Reihenfolge zurück, in der sie zu sehen waren.</summary>
    private static List<string> Clips(PetBrain brain, long fromMs, long toMs, int stepMs = 40)
    {
        var seen = new List<string>();
        for (long ms = fromMs + stepMs; ms <= toMs; ms += stepMs)
        {
            string clip = Clip(brain.Advance(At(ms), Home));
            if (seen.Count == 0 || seen[^1] != clip) seen.Add(clip);
        }
        return seen;
    }

    /// <summary>Wie Only; zu jedem Bild ist bekannt, wohin es sich bewegt.</summary>
    private static PetManifest Moving(params string[] names)
    {
        var still = Only(names);
        return new PetManifest(still.Fps, still.Width, still.Height, still.FeetY, still.HeightPx,
            [.. still.Clips.Select(clip => clip with { Motion = [.. Enumerable.Repeat(1.0, clip.Frames)] })]);
    }

    private static (PetFrame? Next, double Progress) Way(PetPicture? picture) => (picture!.Value.Next, picture.Value.Progress);
    private static PetFrame Frame(PetPicture? picture) => picture!.Value.Frame;
    private static string Clip(PetPicture? picture) => Frame(picture).Clip;
    private static string? Under(PetPicture? picture) => picture!.Value.Under?.Clip;
}
