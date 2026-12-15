using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Jarvis.Core.Updates;

/// <summary>
/// Baut das Paket eines Releases samt latest.json und prüft die fertigen Dateien so, wie Jarvis sie beim Update prüft:
/// Signatur über die exakten Bytes, Inhalt, Version, Prüfsumme und die Programmdateien im Paket.
/// </summary>
public static class ReleasePackage
{
    public const string PackageFileName = "Jarvis-win-x64.zip";

    /// <summary>Packt den Inhalt von publish\ (Dateien direkt im Zip) und schreibt latest.json daneben.</summary>
    /// <exception cref="FormatException">Version taugt nicht für ein Release oder eine Programmdatei fehlt.</exception>
    public static void CreatePackage(string publishDirectory, string outputDirectory, string version)
    {
        if (!IsReleaseVersion(version)) throw new FormatException($"„{version}“ ist keine fertige Version wie 0.2.0.");
        var missing = UpdateInstaller.RequiredFiles.FirstOrDefault(name => !File.Exists(Path.Combine(publishDirectory, name)));
        if (missing is not null) throw new FormatException($"{missing} fehlt in {publishDirectory}.");

        Directory.CreateDirectory(outputDirectory);
        var zipPath = Path.Combine(outputDirectory, PackageFileName);
        ZipFile.CreateFromDirectory(publishDirectory, zipPath);
        File.WriteAllBytes(Path.Combine(outputDirectory, ReleaseFeed.ManifestAssetName), CreateManifest(zipPath, version));
    }

    /// <summary>Inhalt von latest.json für das Paket; Jarvis liest damit genau diese Datei.</summary>
    /// <param name="version">Fertige Version wie 0.2.0, ohne v und ohne Vorab-Kennung.</param>
    /// <exception cref="FormatException">Version oder Dateiname taugen nicht für ein Release.</exception>
    public static byte[] CreateManifest(string zipPath, string version)
    {
        if (!IsReleaseVersion(version)) throw new FormatException($"„{version}“ ist keine fertige Version wie 0.2.0.");
        var zipName = Path.GetFileName(zipPath);
        if (!ConsoleUpdateManifest.IsSafeZipName(zipName)) throw new FormatException($"„{zipName}“ taugt nicht als Paketname.");

        string sha256;
        using (var zip = File.OpenRead(zipPath)) sha256 = Convert.ToHexString(SHA256.HashData(zip)).ToLowerInvariant();
        return JsonSerializer.SerializeToUtf8Bytes(new { version, zip = zipName, sha256 });
    }

    /// <summary>Prüft latest.json, latest.json.sig und das Paket in einem Ordner.</summary>
    /// <returns>null, wenn Jarvis das Release annehmen und einspielen würde, sonst der Grund.</returns>
    public static string? Verify(string directory, string version, UpdateVerifier verifier)
    {
        var manifestPath = Path.Combine(directory, ReleaseFeed.ManifestAssetName);
        var signaturePath = Path.Combine(directory, ReleaseFeed.SignatureAssetName);
        if (!File.Exists(manifestPath) || !File.Exists(signaturePath))
            return $"{ReleaseFeed.ManifestAssetName} oder {ReleaseFeed.SignatureAssetName} fehlt in {directory}.";

        var manifestBytes = File.ReadAllBytes(manifestPath);
        // Wie in der App: die Signatur kommt als ASCII-Text, Zeilenumbrüche am Ende stören nicht.
        var signature = Encoding.ASCII.GetString(File.ReadAllBytes(signaturePath));
        if (!verifier.IsSignatureValid(manifestBytes, signature))
            return "Die Signatur passt nicht zum öffentlichen Schlüssel in UpdateVerifier.cs.";

        ConsoleUpdateManifest manifest;
        try
        {
            manifest = ConsoleUpdateManifest.Parse(manifestBytes);
        }
        catch (FormatException ex)
        {
            return ex.Message;
        }
        if (!ConsoleVersion.TryParse(version, out var expected) || manifest.Version != expected)
            return $"latest.json nennt {manifest.Version}, das Release ist {version}.";

        var zipPath = Path.Combine(directory, manifest.Zip);
        if (!File.Exists(zipPath)) return $"{manifest.Zip} fehlt in {directory}.";
        using (var zip = File.OpenRead(zipPath))
        {
            if (!UpdateVerifier.MatchesHash(zip, manifest.Sha256)) return $"{manifest.Zip} passt nicht zur Prüfsumme in latest.json.";
        }
        string? missing;
        try
        {
            missing = FindMissingProgramFile(zipPath);
        }
        catch (InvalidDataException)
        {
            return $"{manifest.Zip} ist kein gültiges Zip.";
        }
        return missing is null ? null : $"{missing} liegt nicht oben im Paket; der Wächter würde das Update verwerfen.";
    }

    /// <summary>Jarvis bietet keine Vorabversionen an, deshalb gibt es auch keine Releases dafür.</summary>
    public static bool IsReleaseVersion(string? version) =>
        ConsoleVersion.TryParse(version, out var parsed) && !parsed.IsPrerelease && parsed.ToString() == version;

    /// <summary>Der Wächter erwartet die Programmdateien direkt im Zip, nicht in einem Unterordner.</summary>
    /// <exception cref="InvalidDataException">Die Datei ist kein Zip.</exception>
    private static string? FindMissingProgramFile(string zipPath)
    {
        using var zip = ZipFile.OpenRead(zipPath);
        var rootFiles = zip.Entries.Select(entry => entry.FullName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return UpdateInstaller.RequiredFiles.FirstOrDefault(name => !rootFiles.Contains(name));
    }
}
