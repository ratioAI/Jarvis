using System.Security.Cryptography;
using Jarvis.Core.Updates;

// Befehle für ein Release; der Release-Workflow ruft sie der Reihe nach auf:
//   package <publish> <Ziel> <Version>  packt publish\ und schreibt latest.json in den Zielordner
//   sign <latest.json>                  schreibt latest.json.sig; privater Schlüssel (PKCS#8, Base64) in UPDATE_SIGNING_KEY
//   verify <Ordner> <Version>           prüft die Dateien so, wie Jarvis sie beim Update prüft
const string KeyVariable = "UPDATE_SIGNING_KEY";
const int Failed = 1;
const int UsageError = 2;

try
{
    return args switch
    {
        ["package", var publish, var output, var version] => CreatePackage(publish, output, version),
        ["sign", var path] => Sign(path),
        ["verify", var directory, var version] => Verify(directory, version),
        _ => PrintUsage(),
    };
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException or CryptographicException)
{
    Console.Error.WriteLine($"Fehlgeschlagen: {ex.Message}");
    return Failed;
}

static int CreatePackage(string publish, string output, string version)
{
    ReleasePackage.CreatePackage(publish, output, version);
    Console.WriteLine($"{ReleasePackage.PackageFileName} und {ReleaseFeed.ManifestAssetName} für {version} in {output} geschrieben");
    return 0;
}

static int Sign(string path)
{
    var privateKey = Environment.GetEnvironmentVariable(KeyVariable);
    if (string.IsNullOrWhiteSpace(privateKey))
    {
        Console.Error.WriteLine($"Die Umgebungsvariable {KeyVariable} (privater Schlüssel) ist nicht gesetzt.");
        return UsageError;
    }
    var manifest = File.ReadAllBytes(path);
    var signature = ReleaseSigner.Sign(manifest, privateKey);
    // Eine Signatur, die Jarvis nicht annimmt, soll gar nicht erst entstehen.
    if (!new UpdateVerifier().IsSignatureValid(manifest, signature))
    {
        Console.Error.WriteLine("Der private Schlüssel passt nicht zum öffentlichen Schlüssel in UpdateVerifier.cs.");
        return Failed;
    }
    File.WriteAllText(path + ".sig", signature + "\n");
    Console.WriteLine($"{Path.GetFileName(path)}.sig geschrieben");
    return 0;
}

static int Verify(string directory, string version)
{
    var problem = ReleasePackage.Verify(directory, version, new UpdateVerifier());
    if (problem is not null)
    {
        Console.Error.WriteLine(problem);
        return Failed;
    }
    Console.WriteLine($"Release {version} ist gültig signiert und vollständig");
    return 0;
}

static int PrintUsage()
{
    Console.Error.WriteLine("Befehle: package <publish-Ordner> <Zielordner> <Version> | sign <latest.json> | verify <Ordner> <Version>");
    return UsageError;
}
