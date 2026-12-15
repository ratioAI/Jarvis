using System.Text;
using Jarvis.Core.Updates;

namespace Jarvis.Tests.Updates;

public class ReleaseFeedTests
{
    private static readonly byte[] Sample = File.ReadAllBytes(Path.Combine("Samples", "Updates", "releases.json"));

    private static ConsoleVersion V(string text) => ConsoleVersion.Parse(text);

    [Fact]
    public void Feed_PicksNewestConsoleTag()
    {
        var release = ReleaseFeed.FindNewer(Sample, ReleaseFeed.DefaultTagPrefix, V("0.1.0"));

        Assert.NotNull(release);
        Assert.Equal(V("0.2.0"), release.Version);
        Assert.Equal(
            "https://github.com/ratioAI/Jarvis/releases/download/v0.2.0/Jarvis-win-x64.zip",
            release.AssetUrl("Jarvis-win-x64.zip"));
        Assert.NotNull(release.AssetUrl(ReleaseFeed.ManifestAssetName));
        Assert.NotNull(release.AssetUrl(ReleaseFeed.SignatureAssetName));
        Assert.Null(release.AssetUrl("fehlt.zip"));
    }

    [Fact]
    public void Feed_IgnoresTagsWithoutPrefix()
    {
        // Die Tags der früheren Android-Testversionen und eine falsche Schreibweise des Präfixes.
        var foreign = Encoding.UTF8.GetBytes("""
            [
              { "tag_name": "wake", "draft": false, "prerelease": false, "assets": [] },
              { "tag_name": "test", "draft": false, "prerelease": false, "assets": [] },
              { "tag_name": "V5.0.0", "draft": false, "prerelease": false, "assets": [] }
            ]
            """);

        Assert.Null(ReleaseFeed.FindNewer(foreign, ReleaseFeed.DefaultTagPrefix, V("0.1.0")));
        Assert.Equal(V("0.2.0"), ReleaseFeed.FindNewer(Sample, ReleaseFeed.DefaultTagPrefix, V("0.1.0"))?.Version);
    }

    [Fact]
    public void Feed_IgnoresDraftsAndPrereleases()
    {
        // Im Beispiel sind 0.2.1 (Entwurf), 0.3.0-beta.1 (Vorabversion im Tag) und 9.0.0 (als Vorabversion markiert) neuer.
        var release = ReleaseFeed.FindNewer(Sample, ReleaseFeed.DefaultTagPrefix, V("0.1.0"));

        Assert.Equal(V("0.2.0"), release?.Version);
    }

    [Theory]
    [InlineData("0.2.0")]
    [InlineData("0.3.0")]
    [InlineData("0.2.1-beta.1")]
    public void Feed_NothingNewer(string current)
    {
        Assert.Null(ReleaseFeed.FindNewer(Sample, ReleaseFeed.DefaultTagPrefix, V(current)));
    }

    [Fact]
    public void Feed_BlankPrefixMeansDefaultTags()
    {
        Assert.Equal(V("0.2.0"), ReleaseFeed.FindNewer(Sample, " ", V("0.1.0"))?.Version);
    }

    [Theory]
    [InlineData("{ \"message\": \"Not Found\" }")]
    [InlineData("<html>")]
    [InlineData("")]
    public void Feed_RejectsMalformedResponse(string body)
    {
        Assert.Throws<FormatException>(() => ReleaseFeed.FindNewer(Encoding.UTF8.GetBytes(body), "v", V("0.1.0")));
    }

    [Fact]
    public void Feed_ApiAddressFromRepository()
    {
        Assert.Equal("https://api.github.com/repos/ratioAI/Jarvis/releases?per_page=30",
            ReleaseFeed.ReleasesUri("ratioAI/Jarvis")?.AbsoluteUri);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Jarvis")]
    [InlineData("ratioAI/Jarvis/extra")]
    [InlineData("../Jarvis")]
    [InlineData("ratioAI/..")]
    [InlineData("ratio AI/Jarvis")]
    [InlineData("ratioAI/Jarvis?x=1")]
    public void Feed_RejectsOddRepository(string? repository)
    {
        Assert.Null(ReleaseFeed.ReleasesUri(repository));
    }
}
