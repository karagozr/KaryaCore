using System.Security.Cryptography;
using System.Text;

namespace Karya.Core.Security;

/// <summary>RSA-OAEP ile sarılmış, AES-256-GCM tabanlı sürümlü secret koruması.</summary>
public static class KaryaSecretProtector
{
    public const string Prefix = "karya:secret:";

    public static bool IsProtected(string? value) => value?.StartsWith(Prefix, StringComparison.Ordinal) == true;

    public static string Encrypt(string plainText, string publicKeyPem)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(plainText);
        ArgumentException.ThrowIfNullOrWhiteSpace(publicKeyPem);

        var key = RandomNumberGenerator.GetBytes(32);
        var nonce = RandomNumberGenerator.GetBytes(12);
        var tag = new byte[16];
        var plain = Encoding.UTF8.GetBytes(plainText);
        var cipher = new byte[plain.Length];

        using (var aes = new AesGcm(key, tag.Length))
            aes.Encrypt(nonce, plain, cipher, tag, Encoding.UTF8.GetBytes(Prefix));

        using var rsa = RSA.Create();
        rsa.ImportFromPem(publicKeyPem);
        var wrappedKey = rsa.Encrypt(key, RSAEncryptionPadding.OaepSHA256);
        CryptographicOperations.ZeroMemory(key);
        CryptographicOperations.ZeroMemory(plain);

        return Prefix + string.Join('.', Encode(wrappedKey), Encode(nonce), Encode(tag), Encode(cipher));
    }

    public static string Decrypt(string protectedValue, string privateKeyPem)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(protectedValue);
        ArgumentException.ThrowIfNullOrWhiteSpace(privateKeyPem);
        if (!IsProtected(protectedValue)) return protectedValue;

        var parts = protectedValue[Prefix.Length..].Split('.');
        if (parts.Length != 4) throw new CryptographicException("Geçersiz Karya secret biçimi.");

        using var rsa = RSA.Create();
        rsa.ImportFromPem(privateKeyPem);
        var key = rsa.Decrypt(Decode(parts[0]), RSAEncryptionPadding.OaepSHA256);
        var nonce = Decode(parts[1]);
        var tag = Decode(parts[2]);
        var cipher = Decode(parts[3]);
        var plain = new byte[cipher.Length];

        try
        {
            using var aes = new AesGcm(key, tag.Length);
            aes.Decrypt(nonce, cipher, tag, plain, Encoding.UTF8.GetBytes(Prefix));
            return Encoding.UTF8.GetString(plain);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(plain);
        }
    }

    public static (string PublicKeyPem, string PrivateKeyPem) GenerateKeyPair(int keySize = 3072)
    {
        using var rsa = RSA.Create(keySize);
        return (rsa.ExportSubjectPublicKeyInfoPem(), rsa.ExportPkcs8PrivateKeyPem());
    }

    private static string Encode(byte[] value) => Convert.ToBase64String(value).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] Decode(string value)
    {
        var base64 = value.Replace('-', '+').Replace('_', '/');
        base64 += new string('=', (4 - base64.Length % 4) % 4);
        return Convert.FromBase64String(base64);
    }
}
