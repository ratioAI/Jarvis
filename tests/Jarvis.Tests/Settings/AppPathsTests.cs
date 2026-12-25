using Jarvis.Core.Settings;

namespace Jarvis.Tests.Settings;

public sealed class AppPathsTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "jarvis-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void EnsureCreated_NeverCreatesThePetFolder()
    {
        var paths = new AppPaths(_dir);
        paths.EnsureCreated();

        Assert.Equal(Path.Combine(_dir, "pet"), paths.PetDirectory);
        Assert.True(Directory.Exists(paths.LogsDirectory));
        Assert.False(Directory.Exists(paths.PetDirectory));
    }
}
