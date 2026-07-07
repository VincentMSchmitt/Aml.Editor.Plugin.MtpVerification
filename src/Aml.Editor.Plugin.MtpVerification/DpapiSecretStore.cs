using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Aml.Editor.Plugin.MtpVerification.Core.Services;

namespace Aml.Editor.Plugin.MtpVerification;

public sealed class DpapiSecretStore : ISecretStore
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Aml.Editor.Plugin.MtpVerification.v1");

    private readonly string _path;

    public DpapiSecretStore()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Aml.Editor.Plugin.MtpVerification");
        Directory.CreateDirectory(dir);
        _path = Path.Combine(dir, "apikey.bin");
    }

    public string? GetApiKey()
    {
        if (!File.Exists(_path)) return null;
        try
        {
            var protectedBytes = File.ReadAllBytes(_path);
            var plain = ProtectedData.Unprotect(protectedBytes, Entropy, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(plain);
        }
        catch (CryptographicException)
        {
            return null; // corrupted or written by a different user
        }
    }

    public void SetApiKey(string apiKey)
    {
        var plain = Encoding.UTF8.GetBytes(apiKey);
        var protectedBytes = ProtectedData.Protect(plain, Entropy, DataProtectionScope.CurrentUser);
        File.WriteAllBytes(_path, protectedBytes);
    }

    public void Clear()
    {
        if (File.Exists(_path)) File.Delete(_path);
    }
}
