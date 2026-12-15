using System.Security.Cryptography;

namespace Jarvis.Core.Updates;

/// <summary>Signiert latest.json für ein Release; Jarvis prüft die Signatur mit <see cref="UpdateVerifier"/>.</summary>
public static class ReleaseSigner
{
    private const int KeySizeBits = 256;

    /// <param name="manifest">Die exakten Bytes von latest.json, so wie sie hochgeladen werden.</param>
    /// <param name="privateKey">PKCS#8-Schlüssel (P-256) als Base64.</param>
    /// <returns>Signatur als Base64 von r‖s.</returns>
    public static string Sign(ReadOnlySpan<byte> manifest, string privateKey)
    {
        using var key = ECDsa.Create();
        key.ImportPkcs8PrivateKey(Convert.FromBase64String(privateKey.Trim()), out _);
        if (key.KeySize != KeySizeBits) throw new CryptographicException("Erwartet wird ein P-256-Schlüssel.");
        return Convert.ToBase64String(key.SignData(manifest, HashAlgorithmName.SHA256));
    }
}
