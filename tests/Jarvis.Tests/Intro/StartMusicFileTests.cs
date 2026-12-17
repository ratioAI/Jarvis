using System.Runtime.InteropServices;
using Jarvis.Core.Diagnostics;
using Jarvis.Core.Intro;

namespace Jarvis.Tests.Intro;

public sealed class StartMusicFileTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "jarvis-tests-" + Guid.NewGuid().ToString("N"));
    private readonly FileLog _log;
    private readonly string _music;

    public StartMusicFileTests()
    {
        Directory.CreateDirectory(_dir);
        _log = new FileLog(Path.Combine(_dir, "test.log"));
        _music = Path.Combine(_dir, "start.mp3");
        File.WriteAllBytes(_music, [0]);
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void TryOpen_ReturnsTheOpenedMusic()
    {
        var music = StartMusicFile.TryOpen(_music, path => new FakeMusic(path), _log);

        Assert.Equal(_music, music?.Path);
        Assert.Empty(ReadLog());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void TryOpen_NoFileChosen_StaysSilent(string? path)
    {
        var music = StartMusicFile.TryOpen(path, OpenNever, _log);

        Assert.Null(music);
        Assert.Empty(ReadLog());
    }

    [Fact]
    public void TryOpen_MissingFile_LogsOnceWithoutOpening()
    {
        var music = StartMusicFile.TryOpen(Path.Combine(_dir, "fehlt.mp3"), OpenNever, _log);

        Assert.Null(music);
        Assert.Contains("fehlt", Assert.Single(ReadLog()));
    }

    /// <summary>So melden Media Foundation und WASAPI kaputte oder geschützte Dateien und fehlende Audiogeräte.</summary>
    [Theory]
    [InlineData(typeof(COMException))]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(UnauthorizedAccessException))]
    [InlineData(typeof(InvalidOperationException))]
    [InlineData(typeof(FormatException))]
    public void TryOpen_FailedOpening_LogsOnceAndReturnsNull(Type failure)
    {
        var music = StartMusicFile.TryOpen<FakeMusic>(_music, _ => throw (Exception)Activator.CreateInstance(failure, "kaputt")!, _log);

        Assert.Null(music);
        Assert.Contains("kaputt", Assert.Single(ReadLog()));
    }

    [Fact]
    public void TryOpen_ProgrammingErrorsStayVisible() =>
        Assert.Throws<ArgumentException>(() => StartMusicFile.TryOpen<FakeMusic>(_music, _ => throw new ArgumentException("Fehler im Code"), _log));

    /// <summary>Wirft eine Ausnahme, die TryOpen nicht abfängt, damit ein unerwartetes Öffnen den Test scheitern lässt.</summary>
    private static FakeMusic OpenNever(string path) => throw new Xunit.Sdk.XunitException($"{path} hätte nicht geöffnet werden dürfen");

    private string[] ReadLog() => File.Exists(_log.FilePath) ? File.ReadAllLines(_log.FilePath) : [];

    private sealed record FakeMusic(string Path);
}
