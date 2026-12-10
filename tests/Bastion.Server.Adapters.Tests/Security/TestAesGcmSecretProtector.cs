using System;
using System.Security.Cryptography;
using System.Text;
using Bastion.Server.Adapters.Security;
using Xunit;

namespace Bastion.Server.Adapters.Tests.Security;

public sealed class TestAesGcmSecretProtector
{
    private const int KeyByteCount = 32;
    private const int ShortKeyByteCount = 16;
    private const string Secret = "12345678901234567890";

    private static readonly byte[] _secret = Encoding.ASCII.GetBytes(Secret);

    private readonly AesGcmSecretProtector _protector = new(new byte[KeyByteCount]);

    [Fact]
    public void Unprotect_ProtectedSecret_ReturnsTheSecret()
    {
        byte[] protectedSecret = _protector.Protect(_secret);

        byte[] secret = _protector.Unprotect(protectedSecret);

        Assert.Equal(_secret, secret);
    }

    [Fact]
    public void Unprotect_AlteredCipherText_ThrowsCryptographicException()
    {
        byte[] protectedSecret = _protector.Protect(_secret);
        protectedSecret[^1] ^= byte.MaxValue;

        Action unprotect = () => _protector.Unprotect(protectedSecret);

        Assert.ThrowsAny<CryptographicException>(unprotect);
    }

    [Fact]
    public void Unprotect_OnlyTheHeader_ThrowsCryptographicException()
    {
        byte[] headerOnly = new byte[AesGcmSecretProtector.HeaderByteCount];

        Action unprotect = () => _protector.Unprotect(headerOnly);

        Assert.Throws<CryptographicException>(unprotect);
    }

    [Fact]
    public void Protect_SameSecretTwice_ProtectsItDifferently()
    {
        byte[] firstProtection = _protector.Protect(_secret);

        byte[] secondProtection = _protector.Protect(_secret);

        Assert.NotEqual(firstProtection, secondProtection);
    }

    [Fact]
    public void Constructor_ShortKey_ThrowsArgumentException()
    {
        byte[] shortKey = new byte[ShortKeyByteCount];

        Action create = () => _ = new AesGcmSecretProtector(shortKey);

        Assert.Throws<ArgumentException>("key", create);
    }
}
