using System.Security.Cryptography;

namespace Unarchived.Core.Storage;

/// <summary>Encrypts and decrypts the save files.</summary>
public interface IDataProtector
{
    byte[] Protect(byte[] plain);

    /// <summary>Throws <see cref="CryptographicException"/> when the data can't be decrypted.</summary>
    byte[] Unprotect(byte[] encrypted);
}

/// <summary>
/// Windows DPAPI with current-user scope: the files can't be read as plain text or opened by
/// other Windows accounts. This does not protect against the same account on the same PC.
/// </summary>
public sealed class DpapiProtector : IDataProtector
{
    // Ties the encryption to this app, so another app's DPAPI blob isn't accepted by accident.
    private static readonly byte[] Entropy = "Unarchived.v1"u8.ToArray();

    public static DpapiProtector Instance { get; } = new();

    public byte[] Protect(byte[] plain) =>
        ProtectedData.Protect(plain, Entropy, DataProtectionScope.CurrentUser);

    public byte[] Unprotect(byte[] encrypted) =>
        ProtectedData.Unprotect(encrypted, Entropy, DataProtectionScope.CurrentUser);
}
