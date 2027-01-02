using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Contracts.Accounts;
using Bastion.Contracts.Accounts.Login;
using Bastion.Domain.Auditing;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Accounts.Guests;
using Bastion.Server.Application.Accounts.Login;
using Bastion.Server.Application.Accounts.TwoFactor;
using Bastion.Server.Host.Common;
using CoreWCF;

namespace Bastion.Server.Host.Accounts;

public static class LoginTranslator
{
    public static ClientConnection ToConnection(ClientDevice device, string ipAddress)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(ipAddress);

        string deviceFingerprint = CleanDeviceText(
            device.DeviceFingerprint,
            ClientConnection.MaximumDeviceFingerprintLength);
        string clientVersion = CleanDeviceText(device.ClientVersion, ClientConnection.MaximumClientVersionLength);
        return new ClientConnection(ipAddress, deviceFingerprint, clientVersion);
    }

    public static AccessAttempt ToAttempt(PlayerCredentials credentials, ClientConnection connection, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(credentials);
        ArgumentNullException.ThrowIfNull(connection);

        string enteredIdentifier = (credentials.Identifier ?? string.Empty).Trim();
        return new AccessAttempt(enteredIdentifier, connection, now);
    }

    public static PlayerSession ToSession(LoggedInPlayer player)
    {
        ArgumentNullException.ThrowIfNull(player);

        return new PlayerSession
        {
            Token = player.SessionToken,
            Nickname = player.Nickname,
            PreferredLanguage = player.PreferredLanguage,
            IsGuest = player.IsGuest,
        };
    }

    public static FaultException<InvalidCredentialsFault> ToFault(InvalidCredentialsException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        var fault = new InvalidCredentialsFault();
        return FaultExceptionFactory.Create(fault, rejection);
    }

    public static FaultException<AccountRestrictedFault> ToFault(AccountRestrictedException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        var fault = new AccountRestrictedFault
        {
            Reason = ToReason(rejection.Restriction),
            LockMinutes = rejection.LockMinutes,
            SuspendedUntil = rejection.SuspendedUntil,
        };
        return FaultExceptionFactory.Create(fault, rejection);
    }

    public static FaultException<GuestEntryRejectedFault> ToFault(GuestEntryRejectedException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        var fault = new GuestEntryRejectedFault
        {
            RetryAfterMinutes = rejection.RemainingMinutes,
        };
        return FaultExceptionFactory.Create(fault, rejection);
    }

    public static FaultException<OutdatedClientFault> ToFault(OutdatedClientException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        var fault = new OutdatedClientFault
        {
            MinimumVersion = rejection.MinimumVersion.ToString(),
        };
        return FaultExceptionFactory.Create(fault, rejection);
    }

    public static FaultException<LoginCodeRejectedFault> ToFault(TwoFactorCodeRejectedException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        var fault = new LoginCodeRejectedFault
        {
            Reason = ToReason(rejection.Rejection),
            RemainingAttempts = rejection.RemainingAttempts,
        };
        return FaultExceptionFactory.Create(fault, rejection);
    }

    private static string CleanDeviceText(string? deviceText, int maximumLength)
    {
        string text = deviceText ?? string.Empty;
        IEnumerable<char> keptCharacters = text
            .Where(character => !char.IsControl(character))
            .Take(maximumLength);
        char[] cleanCharacters = [.. keptCharacters];
        string cleanText = new(cleanCharacters);
        return cleanText;
    }

    private static RestrictionReason ToReason(AccountRestriction restriction)
    {
        return restriction switch
        {
            AccountRestriction.Locked => RestrictionReason.Locked,
            AccountRestriction.Pending => RestrictionReason.Pending,
            AccountRestriction.Suspended => RestrictionReason.Suspended,
            AccountRestriction.Banned => RestrictionReason.Banned,
            AccountRestriction.TooManyAttempts => RestrictionReason.TooManyAttempts,
            _ => throw new ArgumentOutOfRangeException(nameof(restriction), restriction, "Unsupported account restriction."),
        };
    }

    private static LoginCodeRejectionReason ToReason(TwoFactorCodeRejection rejection)
    {
        return rejection switch
        {
            TwoFactorCodeRejection.WrongCode => LoginCodeRejectionReason.WrongCode,
            TwoFactorCodeRejection.AttemptsExhausted => LoginCodeRejectionReason.AttemptsExhausted,
            TwoFactorCodeRejection.CodeAlreadyUsed => LoginCodeRejectionReason.CodeAlreadyUsed,
            _ => throw new ArgumentOutOfRangeException(nameof(rejection), rejection, "Unsupported second factor code rejection."),
        };
    }
}
