using Microsoft.Extensions.Configuration;

namespace Karya.Core.Security;

public static class SecureConfigurationExtensions
{
    public const string SecretsDirectoryName = "Secrets";
    public const string PrivateKeyFileName = "private.pem";

    /// <summary>
    /// Anahtar klasörünü hazırlar. Düz değeri olduğu gibi, karya:secret değerini private key ile çözerek döndürür.
    /// </summary>
    public static string? GetSecureConnectionString(this IConfiguration configuration, string name)
    {
        EnsureSecretsDirectory();
        return configuration.GetConnectionString(name).UnprotectConfigurationSecret();
    }

    public static string? UnprotectConfigurationSecret(this string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || !KaryaSecretProtector.IsProtected(value)) return value;
        return KaryaSecretProtector.Decrypt(value, LoadPrivateKey());
    }

    private static string LoadPrivateKey()
    {
        foreach (var directory in SearchDirectories())
        {
            var keyInSecretsDirectory = Path.Combine(directory, SecretsDirectoryName, PrivateKeyFileName);
            if (File.Exists(keyInSecretsDirectory)) return File.ReadAllText(keyInSecretsDirectory);

            var keyInDirectory = Path.Combine(directory, PrivateKeyFileName);
            if (File.Exists(keyInDirectory)) return File.ReadAllText(keyInDirectory);
        }

        var expectedPath = Path.Combine(EnsureSecretsDirectory(), PrivateKeyFileName);
        throw new FileNotFoundException($"Şifreli değerleri çözmek için private key bulunamadı: {expectedPath}");
    }

    private static string EnsureSecretsDirectory()
    {
        var path = Path.Combine(Directory.GetCurrentDirectory(), SecretsDirectoryName);
        Directory.CreateDirectory(path);
        return path;
    }

    private static IEnumerable<string> SearchDirectories()
    {
        var directories = new List<string>();
        var knownDirectories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        AddDirectoryAndParents(Directory.GetCurrentDirectory(), directories, knownDirectories);
        AddDirectoryAndParents(AppContext.BaseDirectory, directories, knownDirectories);

        return directories;
    }

    private static void AddDirectoryAndParents(string path, List<string> directories,
        HashSet<string> knownDirectories)
    {
        var directory = new DirectoryInfo(path);
        while (directory != null)
        {
            if (knownDirectories.Add(directory.FullName)) directories.Add(directory.FullName);
            directory = directory.Parent;
        }
    }
}
