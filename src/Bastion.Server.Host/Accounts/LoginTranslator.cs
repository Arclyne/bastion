using System;
using System.Text;
using Bastion.Contracts.Accounts;
using Bastion.Domain.Auditing;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Host.Common;
using CoreWCF;

namespace Bastion.Server.Host.Accounts;

public static class LoginTranslator
{
    public static ClientConnection ToConnection(ClientDevice device, string ipAddress)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(ipAddress);

        string deviceFingerprint = CleanClientText(
            device.DeviceFingerprint,
            ClientConnection.MaximumDeviceFingerprintLength);
        string clientVersion = CleanClientText(device.ClientVersion, ClientConnection.MaximumClientVersionLength);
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

    public static FaultException<LoginCodeRejectedFault> ToFault(AuthenticatorCodeRejectedException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        var fault = new LoginCodeRejectedFault
        {
            Reason = ToReason(rejection.Rejection),
            RemainingAttempts = rejection.RemainingAttempts,
        };
        return FaultExceptionFactory.Create(fault, rejection);
    }

    private static string CleanClientText(string? receivedText, int maximumLength)
    {
        string text = receivedText ?? string.Empty;
        var cleanText = new StringBuilder(maximumLength);
        foreach (char character in text)
        {
            if (!char.IsControl(character) && cleanText.Length < maximumLength)
            {
                cleanText.Append(character);
            }
        }

        return cleanText.ToString();
    }

    private static RestrictionReason ToReason(AccountRestriction restriction)
    {
        switch (restriction)
        {
            case AccountRestriction.Locked:
                return RestrictionReason.Locked;
            case AccountRestriction.Pending:
                return RestrictionReason.Pending;
            case AccountRestriction.Suspended:
                return RestrictionReason.Suspended;
            case AccountRestriction.Banned:
                return RestrictionReason.Banned;
            default:
                throw new ArgumentOutOfRangeException(nameof(restriction), restriction, "Unsupported account restriction.");
        }
    }

    private static LoginCodeRejectionReason ToReason(AuthenticatorCodeRejection rejection)
    {
        switch (rejection)
        {
            case AuthenticatorCodeRejection.WrongCode:
                return LoginCodeRejectionReason.WrongCode;
            case AuthenticatorCodeRejection.AttemptsExhausted:
                return LoginCodeRejectionReason.AttemptsExhausted;
            case AuthenticatorCodeRejection.CodeAlreadyUsed:
                return LoginCodeRejectionReason.CodeAlreadyUsed;
            default:
                throw new ArgumentOutOfRangeException(nameof(rejection), rejection, "Unsupported authenticator code rejection.");
        }
    }
}
