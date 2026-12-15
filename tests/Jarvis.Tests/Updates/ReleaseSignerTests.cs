using System.Security.Cryptography;
using System.Text;
using Jarvis.Core.Updates;

namespace Jarvis.Tests.Updates;

public class ReleaseSignerTests
{
    private static readonly byte[] Manifest = Encoding.UTF8.GetBytes("{ \"version\": \"0.2.0\", \"zip\": \"Jarvis-win-x64.zip\", \"sha256\": \"" + new string('a', 64) + "\" }");

    private static (string PrivateKey, string PublicKey) NewKey(ECCurve curve)
    {
        using var key = ECDsa.Create(curve);
        return (Convert.ToBase64String(key.ExportPkcs8PrivateKey()), Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()));
    }

    [Fact]
    public void Signer_SignatureIsAcceptedByVerifier()
    {
        var (privateKey, publicKey) = NewKey(ECCurve.NamedCurves.nistP256);

        var signature = ReleaseSigner.Sign(Manifest, privateKey);

        Assert.True(new UpdateVerifier(publicKey).IsSignatureValid(Manifest, signature));
    }

    [Fact]
    public void Signer_OtherKeyIsRejected()
    {
        var (privateKey, _) = NewKey(ECCurve.NamedCurves.nistP256);
        var (_, otherPublicKey) = NewKey(ECCurve.NamedCurves.nistP256);

        var signature = ReleaseSigner.Sign(Manifest, privateKey);

        Assert.False(new UpdateVerifier(otherPublicKey).IsSignatureValid(Manifest, signature));
        Assert.False(new UpdateVerifier().IsSignatureValid(Manifest, signature));
    }

    [Fact]
    public void Signer_RefusesOtherCurves()
    {
        var (privateKey, _) = NewKey(ECCurve.NamedCurves.nistP384);

        Assert.Throws<CryptographicException>(() => ReleaseSigner.Sign(Manifest, privateKey));
    }
}
