using Bastion.Domain.Accounts;
using Xunit;

namespace Bastion.Domain.Tests.Accounts;

public sealed class TestVerificationCodePolicy
{
    private const string SixDigitCode = "482913";

    [Fact]
    public void IsValid_SixDigits_ReturnsTrue()
    {
        bool isValid = VerificationCodePolicy.IsValid(SixDigitCode);

        Assert.True(isValid);
    }

    [Theory]
    [InlineData("48291")]
    [InlineData("4829134")]
    [InlineData("48291a")]
    [InlineData(" 48291")]
    [InlineData("482913\n")]
    [InlineData(null)]
    public void IsValid_NotSixDigits_ReturnsFalse(string? code)
    {
        bool isValid = VerificationCodePolicy.IsValid(code);

        Assert.False(isValid);
    }
}
