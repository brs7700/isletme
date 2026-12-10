using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace IsletmeBulucuPro.Services;

public sealed class ApiKeyVault(string path)
{
    public void Save(string key)
    {
        if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("API anahtarı boş olamaz.", nameof(key));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, ProtectedData.Protect(Encoding.UTF8.GetBytes(key.Trim()), null, DataProtectionScope.CurrentUser));
    }
    public string? Read() => File.Exists(path)
        ? Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser))
        : null;
}
