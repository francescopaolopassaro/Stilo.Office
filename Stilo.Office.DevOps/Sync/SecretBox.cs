using System.Security.Cryptography;
using System.Text;

namespace Stilo.Office.DevOps.Sync;

/// <summary>
/// Encrypts access tokens so they can sit inside the project file. Windows: DPAPI (bound to the Windows user).
/// Elsewhere: AES-GCM with a random key kept in the user's data folder. Either way another user, or a copy of the
/// file on another computer, only sees ciphertext and has to type the token again.
/// </summary>
public static class SecretBox
{
    private static readonly string KeyFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StiloOffice.Data", "secret.key");

    public static string Protect(string plain)
    {
        var data = Encoding.UTF8.GetBytes(plain);
        if (OperatingSystem.IsWindows())
            return "dpapi:" + Convert.ToBase64String(ProtectedData.Protect(data, Encoding.UTF8.GetBytes("Stilo.Office.Project"), DataProtectionScope.CurrentUser));
        var nonce = RandomNumberGenerator.GetBytes(12); var tag = new byte[16]; var cipher = new byte[data.Length];
        using (var aes = new AesGcm(Key(), 16)) aes.Encrypt(nonce, data, cipher, tag);
        return "aes:" + Convert.ToBase64String(nonce.Concat(tag).Concat(cipher).ToArray());
    }

    /// <summary>The token, or null when it cannot be read here (other user, other computer, damaged).</summary>
    public static string? Unprotect(string? box)
    {
        if (string.IsNullOrEmpty(box)) return null;
        try
        {
            var i = box.IndexOf(':'); var raw = Convert.FromBase64String(box[(i + 1)..]);
            if (box.StartsWith("dpapi:") && OperatingSystem.IsWindows())
                return Encoding.UTF8.GetString(ProtectedData.Unprotect(raw, Encoding.UTF8.GetBytes("Stilo.Office.Project"), DataProtectionScope.CurrentUser));
            if (box.StartsWith("aes:"))
            {
                var plain = new byte[raw.Length - 28];
                using var aes = new AesGcm(Key(), 16);
                aes.Decrypt(raw.AsSpan(0, 12), raw.AsSpan(28), raw.AsSpan(12, 16), plain);
                return Encoding.UTF8.GetString(plain);
            }
        }
        catch { }
        return null;
    }

    private static byte[] Key()
    {
        if (File.Exists(KeyFile)) return File.ReadAllBytes(KeyFile);
        Directory.CreateDirectory(Path.GetDirectoryName(KeyFile)!);
        var k = RandomNumberGenerator.GetBytes(32);
        File.WriteAllBytes(KeyFile, k);
        return k;
    }
}
