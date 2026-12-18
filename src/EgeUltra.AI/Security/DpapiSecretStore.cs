using System.Security.Cryptography;
using System.Text;
using EgeUltra.AI.Abstractions;

namespace EgeUltra.AI.Security;

public sealed class DpapiSecretStore : ISecretStore
{
    private readonly string _directory;
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("EGE80Plus.DPAPI.v1");

    public DpapiSecretStore(string? directory = null)
    {
        _directory = directory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EGE80Plus", "Secrets");
        IsAvailable = OperatingSystem.IsWindows();
    }

    public bool IsAvailable { get; }
    public string? LastError { get; private set; }

    public void Save(string keyName, string secret)
    {
        EnsureAvailable();
        Validate(keyName, secret);
        try
        {
            Directory.CreateDirectory(_directory);
            var protectedBytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(secret), Entropy, DataProtectionScope.CurrentUser);
            var temporary = GetPath(keyName) + ".tmp";
            File.WriteAllBytes(temporary, protectedBytes);
            File.Move(temporary, GetPath(keyName), true);
            LastError = null;
        }
        catch (Exception exception) when (exception is CryptographicException or IOException or UnauthorizedAccessException)
        {
            LastError = exception.Message;
            throw;
        }
    }

    public bool TryRead(string keyName, out string secret)
    {
        secret = string.Empty;
        if (!IsAvailable || !File.Exists(GetPath(keyName))) return false;
        try
        {
            var bytes = ProtectedData.Unprotect(File.ReadAllBytes(GetPath(keyName)), Entropy, DataProtectionScope.CurrentUser);
            secret = Encoding.UTF8.GetString(bytes);
            LastError = null;
            return true;
        }
        catch (Exception exception) when (exception is CryptographicException or IOException or UnauthorizedAccessException)
        {
            LastError = exception.Message;
            return false;
        }
    }

    public void Delete(string keyName)
    {
        EnsureAvailable();
        var path = GetPath(keyName);
        if (File.Exists(path)) File.Delete(path);
        LastError = null;
    }

    private string GetPath(string keyName)
    {
        if (string.IsNullOrWhiteSpace(keyName) || keyName.Any(character => character is '/' or '\\' or '.'))
            throw new ArgumentException("Invalid secret name.", nameof(keyName));
        return Path.Combine(_directory, keyName + ".bin");
    }

    private void EnsureAvailable()
    {
        if (!IsAvailable) throw new PlatformNotSupportedException("DPAPI is available only on Windows. Local curriculum mode remains available.");
    }

    private static void Validate(string keyName, string secret)
    {
        if (string.IsNullOrWhiteSpace(keyName)) throw new ArgumentException("Secret name is required.", nameof(keyName));
        if (string.IsNullOrWhiteSpace(secret)) throw new ArgumentException("Secret is required.", nameof(secret));
    }
}
