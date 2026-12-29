using Bastion.Domain.Accounts;
using Xunit;

namespace Bastion.Domain.Tests.Accounts;

public sealed class TestAuthenticatorCodePolicy
{
    private const string SixDigits = "123456";

    [Theory]
    [InlineData("123 456")]
    [InlineData(" 123456 ")]
    [InlineData("123\u00A0456")]
    public void RemoveSpaces_SpacedCode_KeepsTheDigits(string typedCode)
    {
        string code = AuthenticatorCodePolicy.RemoveSpaces(typedCode);

        Assert.Equal(SixDigits, code);
    }

    [Fact]
    public void IsWellFormedCode_SixDigits_ReturnsTrue()
    {
        bool isWellFormed = AuthenticatorCodePolicy.IsWellFormedCode(SixDigits);

        Assert.True(isWellFormed);
    }

    [Theory]
    [InlineData("12345")]
    [InlineData("1234567")]
    [InlineData("12a456")]
    [InlineData("123 56")]
    public void IsWellFormedCode_MalformedCode_ReturnsFalse(string code)
    {
        bool isWellFormed = AuthenticatorCodePolicy.IsWellFormedCode(code);

        Assert.False(isWellFormed);
    }
}
