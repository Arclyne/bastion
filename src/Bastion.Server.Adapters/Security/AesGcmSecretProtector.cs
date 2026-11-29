using System;
using System.Security.Cryptography;

namespace Bastion.Server.Adapters.Security;

public sealed class AesGcmSecretProtector : ISecretProtector
{
    public const int HeaderByteCount = NonceByteCount + TagByteCount;

    private const int KeyByteCount = 32;
    private const int NonceByteCount = 12;
    private const int TagByteCount = 16;

    private readonly byte[] _key;

    public AesGcmSecretProtector(byte[] key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (key.Length != KeyByteCount)
        {
            throw new ArgumentException($"The two-factor key must be {KeyByteCount} bytes long.", nameof(key));
        }

        _key = key;
    }

    public byte[] Protect(byte[] secret)
    {
        ArgumentNullException.ThrowIfNull(secret);

        byte[] nonce = RandomNumberGenerator.GetBytes(NonceByteCount);
        byte[] tag = new byte[TagByteCount];
        byte[] cipherText = new byte[secret.Length];
        using var aesGcm = new AesGcm(_key, TagByteCount);
        aesGcm.Encrypt(nonce, secret, cipherText, tag);
        byte[] protectedSecret = [.. nonce, .. tag, .. cipherText];
        return protectedSecret;
    }

    public byte[] Unprotect(byte[] protectedSecret)
    {
        ArgumentNullException.ThrowIfNull(protectedSecret);
        if (protectedSecret.Length <= HeaderByteCount)
        {
            throw new CryptographicException("The protected second-factor key is too short.");
        }

        ReadOnlySpan<byte> nonce = protectedSecret.AsSpan(0, NonceByteCount);
        ReadOnlySpan<byte> tag = protectedSecret.AsSpan(NonceByteCount, TagByteCount);
        ReadOnlySpan<byte> cipherText = protectedSecret.AsSpan(HeaderByteCount);
        byte[] secret = new byte[cipherText.Length];
        using var aesGcm = new AesGcm(_key, TagByteCount);
        aesGcm.Decrypt(nonce, cipherText, tag, secret);
        return secret;
    }
}
