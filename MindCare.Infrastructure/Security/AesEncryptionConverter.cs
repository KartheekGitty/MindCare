using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace MindCare.Infrastructure.Security;

/// <summary>
/// AES-256-CBC with a fresh random IV per value so identical plaintexts produce distinct ciphertexts.
/// </summary>
public class AesEncryptionConverter : ValueConverter<string, string>
{
    private const string DefaultDevSecret = "MindCare-Dev-Key-Replace-In-Prod-2026!";
    private static byte[] _key = SHA256.HashData(Encoding.UTF8.GetBytes(DefaultDevSecret));

    public static void ConfigureKey(string? secretKey)
    {
        if (!string.IsNullOrWhiteSpace(secretKey))
            _key = SHA256.HashData(Encoding.UTF8.GetBytes(secretKey));
    }

    public AesEncryptionConverter()
        : base(v => Encrypt(v), v => Decrypt(v))
    {
    }

    public static string Encrypt(string plainText)
    {
        if (string.IsNullOrEmpty(plainText))
            return plainText;

        using var aes = Aes.Create();
        aes.Key = _key;
        aes.GenerateIV();

        using var encryptor = aes.CreateEncryptor(aes.Key, aes.IV);
        var plainBytes = Encoding.UTF8.GetBytes(plainText);
        var cipherBytes = encryptor.TransformFinalBlock(plainBytes, 0, plainBytes.Length);

        var result = new byte[aes.IV.Length + cipherBytes.Length];
        Buffer.BlockCopy(aes.IV, 0, result, 0, aes.IV.Length);
        Buffer.BlockCopy(cipherBytes, 0, result, aes.IV.Length, cipherBytes.Length);

        return Convert.ToBase64String(result);
    }

    public static string Decrypt(string cipherText)
    {
        if (string.IsNullOrEmpty(cipherText))
            return cipherText;

        var fullCipher = Convert.FromBase64String(cipherText);
        using var aes = Aes.Create();
        aes.Key = _key;

        var iv = new byte[aes.BlockSize / 8];
        var cipher = new byte[fullCipher.Length - iv.Length];
        Buffer.BlockCopy(fullCipher, 0, iv, 0, iv.Length);
        Buffer.BlockCopy(fullCipher, iv.Length, cipher, 0, cipher.Length);

        aes.IV = iv;
        using var decryptor = aes.CreateDecryptor(aes.Key, aes.IV);
        var plainBytes = decryptor.TransformFinalBlock(cipher, 0, cipher.Length);
        return Encoding.UTF8.GetString(plainBytes);
    }
}
