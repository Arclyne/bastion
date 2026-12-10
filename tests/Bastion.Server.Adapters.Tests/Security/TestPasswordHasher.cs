using System;
using System.Security.Cryptography;
using Bastion.Server.Adapters.Security;
using Bastion.Server.Application.Security;
using Xunit;

namespace Bastion.Server.Adapters.Tests.Security;

public sealed class TestPasswordHasher
{
    private const int PasswordRandomBytes = 12;
    private const string EmptyPassword = "";

    private static readonly string _password = CreateRandomPassword();
    private static readonly string _otherPassword = CreateRandomPassword();

    private readonly PasswordHasher _hasher = new();

    [Fact]
    public void IsPasswordCorrect_SamePassword_ReturnsTrue()
    {
        HashedPassword stored = _hasher.HashNewPassword(_password);

        bool isCorrect = _hasher.IsPasswordCorrect(_password, stored.Hash, stored.Salt);

        Assert.True(isCorrect);
    }

    [Fact]
    public void IsPasswordCorrect_OtherPassword_ReturnsFalse()
    {
        HashedPassword stored = _hasher.HashNewPassword(_password);

        bool isCorrect = _hasher.IsPasswordCorrect(_otherPassword, stored.Hash, stored.Salt);

        Assert.False(isCorrect);
    }

    [Fact]
    public void IsPasswordCorrect_EmptyPasswordStoredAndEntered_ReturnsFalse()
    {
        HashedPassword stored = _hasher.HashNewPassword(EmptyPassword);

        bool isCorrect = _hasher.IsPasswordCorrect(EmptyPassword, stored.Hash, stored.Salt);

        Assert.False(isCorrect);
    }

    [Fact]
    public void IsPasswordCorrect_NoStoredPassword_ReturnsFalse()
    {
        bool isCorrect = _hasher.IsPasswordCorrect(_password, storedHash: null, storedSalt: null);

        Assert.False(isCorrect);
    }

    [Fact]
    public void HashNewPassword_SamePasswordTwice_UsesDifferentSalts()
    {
        HashedPassword firstHash = _hasher.HashNewPassword(_password);

        HashedPassword secondHash = _hasher.HashNewPassword(_password);

        Assert.NotEqual(firstHash.Salt, secondHash.Salt);
    }

    private static string CreateRandomPassword()
    {
        return Convert.ToHexString(RandomNumberGenerator.GetBytes(PasswordRandomBytes));
    }
}
