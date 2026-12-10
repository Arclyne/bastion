using Bastion.Server.Adapters.Security;
using Bastion.Server.Application.Security;
using Xunit;

namespace Bastion.Server.Adapters.Tests.Security;

public sealed class TestPasswordHasher
{
    private const string Password = "Muros-del-bastion-7";
    private const string OtherPassword = "Muros-del-bastion-8";
    private const string EmptyPassword = "";

    private readonly PasswordHasher _hasher = new();

    [Fact]
    public void IsPasswordCorrect_SamePassword_ReturnsTrue()
    {
        HashedPassword stored = _hasher.HashNewPassword(Password);

        bool isCorrect = _hasher.IsPasswordCorrect(Password, stored.Hash, stored.Salt);

        Assert.True(isCorrect);
    }

    [Fact]
    public void IsPasswordCorrect_OtherPassword_ReturnsFalse()
    {
        HashedPassword stored = _hasher.HashNewPassword(Password);

        bool isCorrect = _hasher.IsPasswordCorrect(OtherPassword, stored.Hash, stored.Salt);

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
        bool isCorrect = _hasher.IsPasswordCorrect(Password, storedHash: null, storedSalt: null);

        Assert.False(isCorrect);
    }

    [Fact]
    public void HashNewPassword_SamePasswordTwice_UsesDifferentSalts()
    {
        HashedPassword firstHash = _hasher.HashNewPassword(Password);

        HashedPassword secondHash = _hasher.HashNewPassword(Password);

        Assert.NotEqual(firstHash.Salt, secondHash.Salt);
    }
}
