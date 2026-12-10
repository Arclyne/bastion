using System;
using System.Text;
using Bastion.Server.Adapters.Security;
using Bastion.Server.Application.Security;
using NSubstitute;
using Xunit;

namespace Bastion.Server.Adapters.Tests.Security;

public sealed class TestTotpTwoFactorProvider
{
    private const string RfcSecret = "12345678901234567890";
    private const string StepOneCode = "287082";
    private const long StepOne = 1;
    private const long LastSecondOfStepZero = 29;
    private const long MiddleOfStepTwo = 89;
    private const long MiddleOfStepThree = 119;
    private const long RfcSampleSeconds = 59;
    private const string AccountName = "marta@correo.mx";
    private const string ExpectedSetupUriStart = "otpauth://totp/Bastion:marta%40correo.mx?secret=";
    private const string ExpectedSetupUriEnd = "&issuer=Bastion";

    private static readonly byte[] _rfcSecret = Encoding.ASCII.GetBytes(RfcSecret);

    private readonly TotpTwoFactorProvider _provider;

    public TestTotpTwoFactorProvider()
    {
        ISecretProtector secretProtector = Substitute.For<ISecretProtector>();
        secretProtector.Protect(Arg.Any<byte[]>()).Returns(call => call.Arg<byte[]>());
        secretProtector.Unprotect(Arg.Any<byte[]>()).Returns(call => (byte[])[.. call.Arg<byte[]>()]);
        _provider = new TotpTwoFactorProvider(secretProtector);
    }

    [Theory]
    [InlineData(59, "287082", 1)]
    [InlineData(1111111109, "081804", 37037036)]
    [InlineData(1111111111, "050471", 37037037)]
    [InlineData(1234567890, "005924", 41152263)]
    [InlineData(2000000000, "279037", 66666666)]
    [InlineData(20000000000, "353130", 666666666)]
    public void FindMatchingTimeStep_RfcSample_FindsTheCurrentStep(long unixSeconds, string code, long expectedStep)
    {
        DateTime now = DateTimeOffset.FromUnixTimeSeconds(unixSeconds).UtcDateTime;

        long step = _provider.FindMatchingTimeStep(_rfcSecret, code, now);

        Assert.Equal(expectedStep, step);
    }

    [Theory]
    [InlineData(LastSecondOfStepZero, StepOne)]
    [InlineData(MiddleOfStepTwo, StepOne)]
    [InlineData(MiddleOfStepThree, ITwoFactorProvider.NoMatchingTimeStep)]
    public void FindMatchingTimeStep_CodeOfStepOne_AcceptsOnlyOneStepOfDrift(long unixSeconds, long expectedStep)
    {
        DateTime now = DateTimeOffset.FromUnixTimeSeconds(unixSeconds).UtcDateTime;

        long step = _provider.FindMatchingTimeStep(_rfcSecret, StepOneCode, now);

        Assert.Equal(expectedStep, step);
    }

    [Fact]
    public void FindMatchingTimeStep_LocalTime_ThrowsArgumentException()
    {
        DateTime localNow = DateTimeOffset.FromUnixTimeSeconds(RfcSampleSeconds).LocalDateTime;

        Action findStep = () => _provider.FindMatchingTimeStep(_rfcSecret, StepOneCode, localNow);

        Assert.Throws<ArgumentException>("now", findStep);
    }

    [Fact]
    public void CreateKey_AccountName_BuildsSetupUriWithEscapedAccountAndManualKey()
    {
        AuthenticatorKey key = _provider.CreateKey(AccountName);

        string expectedSetupUri = ExpectedSetupUriStart + key.ManualEntryKey + ExpectedSetupUriEnd;
        Assert.Equal(expectedSetupUri, key.SetupUri);
    }
}
