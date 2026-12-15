using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Jarvis.Core.Updates;

namespace Jarvis.Tests.Updates;

public sealed class ReleasePackageTests : IDisposable
{
    private const string Version = "0.1.0";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "jarvis-release-tests-" + Guid.NewGuid().ToString("N"));
    private readonly string _privateKey;
    private readonly UpdateVerifier _verifier;

    public ReleasePackageTests()
    {
        foreach (var name in UpdateInstaller.RequiredFiles) WriteFile(Path.Combine(PublishDir, name), "Programm");
        WriteFile(Path.Combine(PublishDir, "de", "PresentationCore.resources.dll"), "Sprache");
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        _privateKey = Convert.ToBase64String(key.ExportPkcs8PrivateKey());
        _verifier = new UpdateVerifier(Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()));
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private string PublishDir => Path.Combine(_root, "publish");
    private string DistDir => Path.Combine(_root, "dist");
    private string ZipPath => Path.Combine(DistDir, ReleasePackage.PackageFileName);
    private string ManifestPath => Path.Combine(DistDir, ReleaseFeed.ManifestAssetName);
    private string SignaturePath => Path.Combine(DistDir, ReleaseFeed.SignatureAssetName);

    private static void WriteFile(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    /// <summary>Wie der Release-Workflow: packen, dann latest.json signieren.</summary>
    private void CreateSignedRelease(string version = Version)
    {
        ReleasePackage.CreatePackage(PublishDir, DistDir, version);
        SignManifest();
    }

    private void SignManifest() =>
        File.WriteAllText(SignaturePath, ReleaseSigner.Sign(File.ReadAllBytes(ManifestPath), _privateKey) + "\n");

    [Fact]
    public void Package_PutsProgramFilesAtTopOfZip()
    {
        ReleasePackage.CreatePackage(PublishDir, DistDir, Version);

        using var zip = ZipFile.OpenRead(ZipPath);
        var names = zip.Entries.Select(entry => entry.FullName).ToList();
        Assert.All(UpdateInstaller.RequiredFiles, name => Assert.Contains(name, names));
        Assert.Contains("de/PresentationCore.resources.dll", names);
    }

    [Fact]
    public void Package_ManifestIsReadableByJarvis()
    {
        ReleasePackage.CreatePackage(PublishDir, DistDir, Version);

        var manifest = ConsoleUpdateManifest.Parse(File.ReadAllBytes(ManifestPath));
        Assert.Equal(ConsoleVersion.Parse(Version), manifest.Version);
        Assert.Equal(ReleasePackage.PackageFileName, manifest.Zip);
        using var zip = File.OpenRead(ZipPath);
        Assert.True(UpdateVerifier.MatchesHash(zip, manifest.Sha256));
    }

    [Fact]
    public void Package_RefusesPublishFolderWithoutWatchdog()
    {
        File.Delete(Path.Combine(PublishDir, "Jarvis.Watchdog.exe"));

        Assert.Throws<FormatException>(() => ReleasePackage.CreatePackage(PublishDir, DistDir, Version));
        Assert.False(File.Exists(ZipPath));
    }

    [Theory]
    [InlineData("v0.1.0")]
    [InlineData("0.1.0-beta.1")]
    [InlineData("0.1")]
    [InlineData("00.1.0")]
    [InlineData("0.1.0+abc")]
    [InlineData("")]
    public void Package_RefusesVersionsJarvisWouldNotOffer(string version)
    {
        Assert.Throws<FormatException>(() => ReleasePackage.CreatePackage(PublishDir, DistDir, version));
    }

    [Fact]
    public void Manifest_RefusesUnsafePackageNames()
    {
        var odd = Path.Combine(_root, "Jarvis win.zip");
        File.WriteAllText(odd, "Paketinhalt");

        Assert.Throws<FormatException>(() => ReleasePackage.CreateManifest(odd, Version));
    }

    [Fact]
    public void Verify_AcceptsSignedRelease()
    {
        CreateSignedRelease();

        Assert.Null(ReleasePackage.Verify(DistDir, Version, _verifier));
    }

    [Fact]
    public void Verify_RejectsOtherKey()
    {
        CreateSignedRelease();

        Assert.NotNull(ReleasePackage.Verify(DistDir, Version, new UpdateVerifier()));
    }

    [Fact]
    public void Verify_RejectsOtherVersion()
    {
        CreateSignedRelease();

        Assert.NotNull(ReleasePackage.Verify(DistDir, "0.2.0", _verifier));
    }

    [Fact]
    public void Verify_RejectsChangedPackage()
    {
        CreateSignedRelease();
        File.AppendAllText(ZipPath, "!");

        Assert.NotNull(ReleasePackage.Verify(DistDir, Version, _verifier));
    }

    [Fact]
    public void Verify_RejectsChangedManifest()
    {
        CreateSignedRelease();
        var changed = Encoding.UTF8.GetString(File.ReadAllBytes(ManifestPath)).Replace(Version, "9.9.9");
        File.WriteAllText(ManifestPath, changed);

        Assert.NotNull(ReleasePackage.Verify(DistDir, "9.9.9", _verifier));
    }

    [Fact]
    public void Verify_RejectsMissingSignature()
    {
        CreateSignedRelease();
        File.Delete(SignaturePath);

        Assert.NotNull(ReleasePackage.Verify(DistDir, Version, _verifier));
    }

    [Fact]
    public void Verify_RejectsMissingPackage()
    {
        CreateSignedRelease();
        File.Delete(ZipPath);

        Assert.NotNull(ReleasePackage.Verify(DistDir, Version, _verifier));
    }

    [Fact]
    public void Verify_RejectsProgramFilesInSubfolder()
    {
        // Typischer Fehler beim Packen von Hand: der Ordner publish\ selbst landet im Zip.
        Directory.CreateDirectory(DistDir);
        ZipFile.CreateFromDirectory(PublishDir, ZipPath, CompressionLevel.Optimal, includeBaseDirectory: true);
        File.WriteAllBytes(ManifestPath, ReleasePackage.CreateManifest(ZipPath, Version));
        SignManifest();

        Assert.NotNull(ReleasePackage.Verify(DistDir, Version, _verifier));
    }

    [Fact]
    public void Verify_RejectsPackageThatIsNoZip()
    {
        Directory.CreateDirectory(DistDir);
        File.WriteAllText(ZipPath, "kein Zip");
        File.WriteAllBytes(ManifestPath, ReleasePackage.CreateManifest(ZipPath, Version));
        SignManifest();

        Assert.NotNull(ReleasePackage.Verify(DistDir, Version, _verifier));
    }
}
