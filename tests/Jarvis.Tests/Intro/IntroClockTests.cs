using Jarvis.Core.Intro;

namespace Jarvis.Tests.Intro;

public class IntroClockTests
{
    private readonly ManualTime _time = new();
    private readonly IntroClock _clock;

    public IntroClockTests() => _clock = new IntroClock(_time);

    [Fact]
    public void Elapsed_FollowsAudioWhilePlaying()
    {
        _clock.TakeAudioPosition(Ms(2000));
        _time.Advance(Ms(5000));

        Assert.Equal(Ms(2000), _clock.Elapsed);
    }

    [Fact]
    public void Elapsed_StaysAtZeroBeforeTheMusicStarts()
    {
        _time.Advance(Ms(3000));

        Assert.Equal(TimeSpan.Zero, _clock.Elapsed);
    }

    /// <summary>WASAPI meldet am Ende des Liedes null; das Intro darf deshalb nicht an den Anfang springen.</summary>
    [Fact]
    public void Elapsed_NeverRunsBack()
    {
        _clock.TakeAudioPosition(Ms(3000));
        _clock.TakeAudioPosition(TimeSpan.Zero);

        Assert.Equal(Ms(3000), _clock.Elapsed);
    }

    [Fact]
    public void Elapsed_RunsOnWithTheSystemClockAfterSwitching()
    {
        _clock.TakeAudioPosition(Ms(4000));
        _clock.SwitchToSystemClock();
        _time.Advance(Ms(1500));

        Assert.Equal(Ms(5500), _clock.Elapsed);
    }

    /// <summary>Nach dem Umschalten kann die Ausgabe noch einen veralteten oder falschen Wert liefern.</summary>
    [Fact]
    public void Switching_IgnoresLaterAudioPositions()
    {
        _clock.TakeAudioPosition(Ms(4000));
        _clock.SwitchToSystemClock();
        _time.Advance(Ms(500));
        _clock.TakeAudioPosition(Ms(9000));

        Assert.Equal(Ms(4500), _clock.Elapsed);
    }

    /// <summary>Ausblenden, Liedende und Freigeben schalten nacheinander um; zählen soll der erste Moment.</summary>
    [Fact]
    public void Switching_TwiceKeepsTheFirstMoment()
    {
        _clock.TakeAudioPosition(Ms(1000));
        _clock.SwitchToSystemClock();
        _time.Advance(Ms(1000));
        _clock.SwitchToSystemClock();
        _time.Advance(Ms(1000));

        Assert.Equal(Ms(3000), _clock.Elapsed);
    }

    /// <summary>Wird die Musik ausgeblendet, bevor sie spielt, muss das Intro trotzdem von vorn bis zum Ende laufen.</summary>
    [Fact]
    public void Switching_BeforeTheMusicStartsRunsFromZero()
    {
        _time.Advance(Ms(700));
        _clock.SwitchToSystemClock();
        _time.Advance(Ms(2000));

        Assert.Equal(Ms(2000), _clock.Elapsed);
    }

    /// <summary>Eine hängende Ausgabe meldet keinen Fehler; ohne Umschalten bliebe das Intro stehen und schluckte jede Taste.</summary>
    [Fact]
    public void Stalling_SwitchesToTheSystemClock()
    {
        _clock.TakeAudioPosition(Ms(2000));
        _time.Advance(Ms(500));
        _clock.TakeAudioPosition(Ms(2000));
        _time.Advance(Ms(1000));

        Assert.True(_clock.HasStalled);
        Assert.Equal(Ms(3000), _clock.Elapsed);
    }

    [Fact]
    public void Stalling_ToleratesShortPauses()
    {
        _clock.TakeAudioPosition(Ms(2000));
        _time.Advance(Ms(400));
        _clock.TakeAudioPosition(Ms(2000));
        _time.Advance(Ms(400));
        _clock.TakeAudioPosition(Ms(2400));
        _time.Advance(Ms(400));
        _clock.TakeAudioPosition(Ms(2400));

        Assert.False(_clock.HasStalled);
        Assert.Equal(Ms(2400), _clock.Elapsed);
    }

    /// <summary>Manches Gerät braucht nach dem Start etwas, bis es die ersten Samples abspielt.</summary>
    [Fact]
    public void Stalling_WaitsLongerForTheFirstSound()
    {
        _clock.TakeAudioPosition(TimeSpan.Zero);
        _time.Advance(Ms(900));
        _clock.TakeAudioPosition(TimeSpan.Zero);
        Assert.False(_clock.HasStalled);

        _time.Advance(Ms(100));
        _clock.TakeAudioPosition(TimeSpan.Zero);
        _time.Advance(Ms(500));

        Assert.True(_clock.HasStalled);
        Assert.Equal(Ms(500), _clock.Elapsed);
    }

    /// <summary>Hat die Musik selbst umgeschaltet, etwa beim Ausblenden, hing die Ausgabe nicht.</summary>
    [Fact]
    public void Stalling_IsNotReportedAfterSwitching()
    {
        _clock.TakeAudioPosition(Ms(2000));
        _clock.SwitchToSystemClock();
        _time.Advance(Ms(1000));
        _clock.TakeAudioPosition(Ms(2000));

        Assert.False(_clock.HasStalled);
    }

    private static TimeSpan Ms(int milliseconds) => TimeSpan.FromMilliseconds(milliseconds);

    private sealed class ManualTime : TimeProvider
    {
        private long _ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _ticks;

        public void Advance(TimeSpan span) => _ticks += span.Ticks;
    }
}
