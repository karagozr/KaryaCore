using Microsoft.Extensions.Configuration;

namespace Karya.Core.Security;

public static class SecureConfigurationExtensions
{
    public const string PrivateKeyEnvironmentVariable = "KARYA_SECRETS_PRIVATE_KEY";
    public const string PrivateKeyPathEnvironmentVariable = "KARYA_SECRETS_PRIVATE_KEY_PATH";

    /// <summary>Düz değeri olduğu gibi, karya:secret değerini private key ile çözerek döndürür.</summary>
    public static string? GetSecureConnectionString(this IConfiguration configuration, string name)
        => configuration.GetConnectionString(name).UnprotectConfigurationSecret();

    public static string? UnprotectConfigurationSecret(this string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || !KaryaSecretProtector.IsProtected(value)) return value;
        return KaryaSecretProtector.Decrypt(value, LoadPrivateKey());
    }

    private static string LoadPrivateKey()
    {
        var path = Environment.GetEnvironmentVariable(PrivateKeyPathEnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(path))
            return File.ReadAllText(path);

        var value = Environment.GetEnvironmentVariable(PrivateKeyEnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(value))
        {
            if (value.Contains("BEGIN PRIVATE KEY", StringComparison.Ordinal)) return value.Replace("\\n", "\n");
            return System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(value));
        }

        throw new InvalidOperationException($"Şifreli connection string için {PrivateKeyPathEnvironmentVariable} veya {PrivateKeyEnvironmentVariable} tanımlanmalıdır.");
    }
}
