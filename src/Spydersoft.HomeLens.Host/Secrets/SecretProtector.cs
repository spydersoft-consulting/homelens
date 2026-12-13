using System.Security.Cryptography;
using System.Text;

namespace Spydersoft.HomeLens.Host.Secrets;

/// <summary>AES-256-GCM. The purpose is authenticated, so a value moved to another setting does not decrypt.</summary>
public sealed class SecretProtector
{
    public const int KeySize = 32;
    private const int NonceSize = 12;
    private const int TagSize = 16;

    private readonly byte[] _key;

    public SecretProtector(byte[] key)
    {
        if (key.Length != KeySize)
            throw new ArgumentException($"The master key must be {KeySize} bytes.", nameof(key));
        _key = key;
    }

    public string Protect(string value, string purpose)
    {
        var plain = Encoding.UTF8.GetBytes(value);
        var output = new byte[NonceSize + TagSize + plain.Length];
        RandomNumberGenerator.Fill(output.AsSpan(0, NonceSize));
        using var aes = new AesGcm(_key, TagSize);
        aes.Encrypt(output.AsSpan(0, NonceSize), plain, output.AsSpan(NonceSize + TagSize),
            output.AsSpan(NonceSize, TagSize), Encoding.UTF8.GetBytes(purpose));
        return Convert.ToBase64String(output);
    }

    public string Unprotect(string value, string purpose)
    {
        var input = Convert.FromBase64String(value);
        if (input.Length < NonceSize + TagSize)
            throw new CryptographicException("The value is too short.");

        var plain = new byte[input.Length - NonceSize - TagSize];
        using var aes = new AesGcm(_key, TagSize);
        aes.Decrypt(input.AsSpan(0, NonceSize), input.AsSpan(NonceSize + TagSize),
            input.AsSpan(NonceSize, TagSize), plain, Encoding.UTF8.GetBytes(purpose));
        return Encoding.UTF8.GetString(plain);
    }
}
