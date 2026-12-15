using System.Text;
using Jarvis.Core.Updates;

namespace Jarvis.Tests.Updates;

public class ConsoleUpdateManifestTests
{
    internal const string Hash = "9f86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a08";

    internal static byte[] Json(string version = "0.2.0", string zip = "Jarvis-win-x64.zip", string sha256 = Hash) =>
        Encoding.UTF8.GetBytes($$"""{ "version": "{{version}}", "zip": "{{zip}}", "sha256": "{{sha256}}" }""");

    [Fact]
    public void Manifest_ReadsAllFields()
    {
        var manifest = ConsoleUpdateManifest.Parse(Json(sha256: Hash.ToUpperInvariant()));

        Assert.Equal(ConsoleVersion.Parse("0.2.0"), manifest.Version);
        Assert.Equal("Jarvis-win-x64.zip", manifest.Zip);
        Assert.Equal(Hash, manifest.Sha256);
    }

    [Theory]
    [InlineData("../Jarvis-win-x64.zip")]
    [InlineData("..\\\\Jarvis-win-x64.zip")]
    [InlineData("C:\\\\Temp\\\\Jarvis.zip")]
    [InlineData("updates/Jarvis.zip")]
    [InlineData(".zip")]
    [InlineData(".hidden.zip")]
    [InlineData("Jarvis..zip")]
    [InlineData("Jarvis.exe")]
    [InlineData("Jarvis Konsole.zip")]
    [InlineData("")]
    public void Manifest_RejectsUnsafeZipName(string zip)
    {
        Assert.Throws<FormatException>(() => ConsoleUpdateManifest.Parse(Json(zip: zip)));
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("9f86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a0")]
    [InlineData("9f86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a0g")]
    public void Manifest_RejectsBadHash(string sha256)
    {
        Assert.Throws<FormatException>(() => ConsoleUpdateManifest.Parse(Json(sha256: sha256)));
    }

    [Theory]
    [InlineData("""{ "version": "0.2.0", "zip": "Jarvis-win-x64.zip" }""")]
    [InlineData("""{ "version": 2, "zip": "Jarvis-win-x64.zip", "sha256": "x" }""")]
    [InlineData("""[ "0.2.0" ]""")]
    [InlineData("""{ "version": "zwei", "zip": "Jarvis-win-x64.zip", "sha256": "9f86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a08" }""")]
    [InlineData("kein json")]
    public void Manifest_RejectsMissingOrWrongFields(string json)
    {
        Assert.Throws<FormatException>(() => ConsoleUpdateManifest.Parse(Encoding.UTF8.GetBytes(json)));
    }
}
