using System;
using System.Globalization;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Screens;
using Xunit;

namespace Bastion.Client.Tests.Screens;

public sealed class TestTwoFactorCodeEntry
{
    private const string SixDigitCode = "482913";
    private const string CodeWithLetter = "48a913";
    private const string ShortCode = "48291";
    private const TwoFactorCodeSource UnknownSource = (TwoFactorCodeSource)99;
    private const EmailCodeNotSentReason UnknownReason = (EmailCodeNotSentReason)99;
    private const double WaitSecondsWithFraction = 0.4;
    private const int RoundedUpWaitSeconds = 1;

    public static TheoryData<TwoFactorCodeSource> CodeSources =>
        EnumTheoryData.ListAllValues<TwoFactorCodeSource>();

    public static TheoryData<TwoFactorCodeSource, string> MissingCodeKeys => new()
    {
        { TwoFactorCodeSource.Authenticator, nameof(Strings.TwoFactorCodeRequired) },
        { TwoFactorCodeSource.Email, nameof(Strings.TwoFactorEmailCodeRequired) },
    };

    public static TheoryData<TwoFactorCodeSource, string> EmailCodeButtonKeys => new()
    {
        { TwoFactorCodeSource.Authenticator, nameof(Strings.TwoFactorEmailCodeButton) },
        { TwoFactorCodeSource.Email, nameof(Strings.VerificationResendButton) },
    };

    public static TheoryData<TwoFactorCodeSource, string> WrongCodeMessages => new()
    {
        { TwoFactorCodeSource.Authenticator, Strings.TwoFactorWrongCode },
        { TwoFactorCodeSource.Email, Strings.TwoFactorEmailCodeWrong },
    };

    [Theory]
    [MemberData(nameof(CodeSources))]
    public void IsWellFormed_SixDigits_ReturnsTrue(TwoFactorCodeSource source)
    {
        bool isWellFormed = TwoFactorCodeEntry.IsWellFormed(source, SixDigitCode);

        Assert.True(isWellFormed);
    }

    [Theory]
    [MemberData(nameof(CodeSources))]
    public void IsWellFormed_CodeWithLetter_ReturnsFalse(TwoFactorCodeSource source)
    {
        bool isWellFormed = TwoFactorCodeEntry.IsWellFormed(source, CodeWithLetter);

        Assert.False(isWellFormed);
    }

    [Theory]
    [MemberData(nameof(CodeSources))]
    public void IsWellFormed_ShortCode_ReturnsFalse(TwoFactorCodeSource source)
    {
        bool isWellFormed = TwoFactorCodeEntry.IsWellFormed(source, ShortCode);

        Assert.False(isWellFormed);
    }

    [Fact]
    public void IsWellFormed_NullCode_ThrowsArgumentNullException()
    {
        Action isWellFormed = () => TwoFactorCodeEntry.IsWellFormed(TwoFactorCodeSource.Email, null!);

        Assert.Throws<ArgumentNullException>("code", isWellFormed);
    }

    [Fact]
    public void IsWellFormed_UnknownSource_ThrowsArgumentOutOfRangeException()
    {
        Action isWellFormed = () => TwoFactorCodeEntry.IsWellFormed(UnknownSource, SixDigitCode);

        Assert.Throws<ArgumentOutOfRangeException>("source", isWellFormed);
    }

    [Theory]
    [MemberData(nameof(MissingCodeKeys))]
    public void ChooseMissingCodeKey_AnySource_ReturnsItsKey(TwoFactorCodeSource source, string expectedKey)
    {
        string textKey = TwoFactorCodeEntry.ChooseMissingCodeKey(source);

        Assert.Equal(expectedKey, textKey);
    }

    [Fact]
    public void ChooseMissingCodeKey_UnknownSource_ThrowsArgumentOutOfRangeException()
    {
        Action chooseKey = () => TwoFactorCodeEntry.ChooseMissingCodeKey(UnknownSource);

        Assert.Throws<ArgumentOutOfRangeException>("source", chooseKey);
    }

    [Theory]
    [MemberData(nameof(EmailCodeButtonKeys))]
    public void ChooseEmailCodeButtonKey_AnySource_ReturnsItsKey(TwoFactorCodeSource source, string expectedKey)
    {
        string textKey = TwoFactorCodeEntry.ChooseEmailCodeButtonKey(source);

        Assert.Equal(expectedKey, textKey);
    }

    [Fact]
    public void ChooseEmailCodeButtonKey_UnknownSource_ThrowsArgumentOutOfRangeException()
    {
        Action chooseKey = () => TwoFactorCodeEntry.ChooseEmailCodeButtonKey(UnknownSource);

        Assert.Throws<ArgumentOutOfRangeException>("source", chooseKey);
    }

    [Theory]
    [MemberData(nameof(WrongCodeMessages))]
    public void ChooseWrongCodeMessage_AnySource_ReturnsItsMessage(TwoFactorCodeSource source, string expectedMessage)
    {
        string message = TwoFactorCodeEntry.ChooseWrongCodeMessage(source);

        Assert.Equal(expectedMessage, message);
    }

    [Fact]
    public void ChooseWrongCodeMessage_UnknownSource_ThrowsArgumentOutOfRangeException()
    {
        Action chooseMessage = () => TwoFactorCodeEntry.ChooseWrongCodeMessage(UnknownSource);

        Assert.Throws<ArgumentOutOfRangeException>("source", chooseMessage);
    }

    [Fact]
    public void DescribeNotSent_TooSoon_RoundsTheWaitUp()
    {
        EmailCodeNotSentException notSent = CreateNotSent(EmailCodeNotSentReason.TooSoon);
        string expectedMessage = string.Format(
            CultureInfo.CurrentCulture,
            Strings.VerificationResendWaitFormat,
            RoundedUpWaitSeconds);

        string message = TwoFactorCodeEntry.DescribeNotSent(notSent);

        Assert.Equal(expectedMessage, message);
    }

    [Fact]
    public void DescribeNotSent_DeliveryFailed_AsksToTryAgain()
    {
        EmailCodeNotSentException notSent = CreateNotSent(EmailCodeNotSentReason.DeliveryFailed);

        string message = TwoFactorCodeEntry.DescribeNotSent(notSent);

        Assert.Equal(Strings.VerificationResendFailed, message);
    }

    [Fact]
    public void DescribeNotSent_UnknownReason_ThrowsArgumentOutOfRangeException()
    {
        EmailCodeNotSentException notSent = CreateNotSent(UnknownReason);

        Action describeNotSent = () => TwoFactorCodeEntry.DescribeNotSent(notSent);

        Assert.Throws<ArgumentOutOfRangeException>("notSent", describeNotSent);
    }

    [Fact]
    public void DescribeNotSent_NullFailure_ThrowsArgumentNullException()
    {
        Action describeNotSent = () => TwoFactorCodeEntry.DescribeNotSent(null!);

        Assert.Throws<ArgumentNullException>("notSent", describeNotSent);
    }

    [Fact]
    public void CanReturnToEmail_TooSoonAfterAnEarlierCode_ReturnsTrue()
    {
        EmailCodeNotSentException notSent = CreateNotSent(EmailCodeNotSentReason.TooSoon);

        bool canReturnToEmail = TwoFactorCodeEntry.CanReturnToEmail(TwoFactorCodeSource.Authenticator, hasSentEmailCode: true, notSent);

        Assert.True(canReturnToEmail);
    }

    [Fact]
    public void CanReturnToEmail_NoEarlierCode_ReturnsFalse()
    {
        EmailCodeNotSentException notSent = CreateNotSent(EmailCodeNotSentReason.TooSoon);

        bool canReturnToEmail = TwoFactorCodeEntry.CanReturnToEmail(TwoFactorCodeSource.Authenticator, hasSentEmailCode: false, notSent);

        Assert.False(canReturnToEmail);
    }

    [Fact]
    public void CanReturnToEmail_DeliveryFailed_ReturnsFalse()
    {
        EmailCodeNotSentException notSent = CreateNotSent(EmailCodeNotSentReason.DeliveryFailed);

        bool canReturnToEmail = TwoFactorCodeEntry.CanReturnToEmail(TwoFactorCodeSource.Authenticator, hasSentEmailCode: true, notSent);

        Assert.False(canReturnToEmail);
    }

    [Fact]
    public void CanReturnToEmail_AlreadyOnTheEmail_ReturnsFalse()
    {
        EmailCodeNotSentException notSent = CreateNotSent(EmailCodeNotSentReason.TooSoon);

        bool canReturnToEmail = TwoFactorCodeEntry.CanReturnToEmail(TwoFactorCodeSource.Email, hasSentEmailCode: true, notSent);

        Assert.False(canReturnToEmail);
    }

    [Fact]
    public void CanReturnToEmail_NullFailure_ThrowsArgumentNullException()
    {
        Action checkReturn = () => TwoFactorCodeEntry.CanReturnToEmail(TwoFactorCodeSource.Authenticator, hasSentEmailCode: true, null!);

        Assert.Throws<ArgumentNullException>("notSent", checkReturn);
    }

    private static EmailCodeNotSentException CreateNotSent(EmailCodeNotSentReason reason)
    {
        var cause = new InvalidOperationException();
        var retryDelay = TimeSpan.FromSeconds(WaitSecondsWithFraction);
        return new EmailCodeNotSentException(reason, retryDelay, cause);
    }
}
