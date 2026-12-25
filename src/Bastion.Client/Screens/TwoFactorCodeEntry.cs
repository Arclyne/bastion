using System;
using System.Globalization;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Domain.Accounts;

namespace Bastion.Client.Screens;

public static class TwoFactorCodeEntry
{
    public static bool IsWellFormed(TwoFactorCodeSource source, string code)
    {
        ArgumentNullException.ThrowIfNull(code);

        return source switch
        {
            TwoFactorCodeSource.Authenticator => AuthenticatorCodePolicy.IsWellFormedCode(code),
            TwoFactorCodeSource.Email => VerificationCodePolicy.IsValid(code),
            _ => throw new ArgumentOutOfRangeException(nameof(source), source, "Unsupported code source."),
        };
    }

    public static string ChooseMissingCodeKey(TwoFactorCodeSource source)
    {
        return source switch
        {
            TwoFactorCodeSource.Authenticator => nameof(Strings.TwoFactorCodeRequired),
            TwoFactorCodeSource.Email => nameof(Strings.TwoFactorEmailCodeRequired),
            _ => throw new ArgumentOutOfRangeException(nameof(source), source, "Unsupported code source."),
        };
    }

    public static string ChooseEmailCodeButtonKey(TwoFactorCodeSource source)
    {
        return source switch
        {
            TwoFactorCodeSource.Authenticator => nameof(Strings.TwoFactorEmailCodeButton),
            TwoFactorCodeSource.Email => nameof(Strings.VerificationResendButton),
            _ => throw new ArgumentOutOfRangeException(nameof(source), source, "Unsupported code source."),
        };
    }

    public static string ChooseWrongCodeMessage(TwoFactorCodeSource source)
    {
        return source switch
        {
            TwoFactorCodeSource.Authenticator => Strings.TwoFactorWrongCode,
            TwoFactorCodeSource.Email => Strings.TwoFactorEmailCodeWrong,
            _ => throw new ArgumentOutOfRangeException(nameof(source), source, "Unsupported code source."),
        };
    }

    public static string DescribeNotSent(EmailCodeNotSentException notSent)
    {
        ArgumentNullException.ThrowIfNull(notSent);

        return notSent.Reason switch
        {
            EmailCodeNotSentReason.TooSoon => FormatWait(notSent.RetryDelay),
            EmailCodeNotSentReason.DeliveryFailed => Strings.VerificationResendFailed,
            _ => throw new ArgumentOutOfRangeException(nameof(notSent), notSent.Reason, "Unsupported email code failure."),
        };
    }

    public static bool CanReturnToEmail(
        TwoFactorCodeSource source,
        bool hasSentEmailCode,
        EmailCodeNotSentException notSent)
    {
        ArgumentNullException.ThrowIfNull(notSent);

        bool isUsingTheApp = source == TwoFactorCodeSource.Authenticator;
        bool isEarlierCodeStillPending = hasSentEmailCode && notSent.Reason == EmailCodeNotSentReason.TooSoon;
        bool canReturnToEmail = isUsingTheApp && isEarlierCodeStillPending;
        return canReturnToEmail;
    }

    private static string FormatWait(TimeSpan retryDelay)
    {
        double roundedUpSeconds = Math.Ceiling(retryDelay.TotalSeconds);
        int waitSeconds = (int)roundedUpSeconds;
        return string.Format(CultureInfo.CurrentCulture, Strings.VerificationResendWaitFormat, waitSeconds);
    }
}
