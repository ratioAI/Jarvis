using System.Security.Cryptography;
using Jarvis.Core.Updates;

// Aufruf: dotnet run --project tools/Jarvis.ReleaseTool -- sign <latest.json>
// Schreibt <latest.json>.sig; der private Schlüssel (PKCS#8, Base64) steht in UPDATE_SIGNING_KEY.
const string KeyVariable = "UPDATE_SIGNING_KEY";
const int SigningFailed = 1;
const int UsageError = 2;

if (args is not ["sign", var path])
{
    Console.Error.WriteLine("Befehl: sign <Datei>");
    return UsageError;
}

var privateKey = Environment.GetEnvironmentVariable(KeyVariable);
if (string.IsNullOrWhiteSpace(privateKey))
{
    Console.Error.WriteLine($"Die Umgebungsvariable {KeyVariable} (privater Schlüssel) ist nicht gesetzt.");
    return UsageError;
}

try
{
    var manifest = File.ReadAllBytes(path);
    var signature = ReleaseSigner.Sign(manifest, privateKey);
    // Eine Signatur, die Jarvis nicht annimmt, soll gar nicht erst entstehen.
    if (!new UpdateVerifier().IsSignatureValid(manifest, signature))
    {
        Console.Error.WriteLine("Der private Schlüssel passt nicht zum öffentlichen Schlüssel in UpdateVerifier.cs.");
        return SigningFailed;
    }
    File.WriteAllText(path + ".sig", signature + "\n");
    Console.WriteLine($"{Path.GetFileName(path)}.sig geschrieben");
    return 0;
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException or CryptographicException)
{
    Console.Error.WriteLine($"Signieren fehlgeschlagen: {ex.Message}");
    return SigningFailed;
}
