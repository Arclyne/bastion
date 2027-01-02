using System;
using System.Collections.Generic;
using System.ServiceModel;
using Bastion.Client.Networking.Accounts.Login;
using Bastion.Client.Networking.Accounts.Settings;
using Bastion.Client.Networking.Accounts.TwoFactor;
using Bastion.Client.Networking.Channels;
using Bastion.Contracts.Accounts;
using Bastion.Contracts.Accounts.Login;
using Bastion.Contracts.Accounts.Settings;
using Bastion.Contracts.Accounts.TwoFactor;
using ContractEmailCodeNotSentReason = Bastion.Contracts.Accounts.EmailCodeNotSentReason;

namespace Bastion.Client.Networking.Accounts;

public static class AccountContractTranslator
{
    private const AccountRestriction NoRestriction = (AccountRestriction)(-1);
    private const TwoFactorRejection NoRejection = (TwoFactorRejection)(-1);
    private const LoginCodeRejection NoLoginCodeRejection = (LoginCodeRejection)(-1);
    private const PasswordChangeRejection NoPasswordChangeRejection = (PasswordChangeRejection)(-1);
    private const EmailCodeNotSentReason NoNotSentReason = (EmailCodeNotSentReason)(-1);

    private static readonly IReadOnlyDictionary<RestrictionReason, AccountRestriction> _restrictionsByReason =
        new Dictionary<RestrictionReason, AccountRestriction>
        {
            [RestrictionReason.Locked] = AccountRestriction.Locked,
            [RestrictionReason.Pending] = AccountRestriction.Pending,
            [RestrictionReason.Suspended] = AccountRestriction.Suspended,
            [RestrictionReason.Banned] = AccountRestriction.Banned,
            [RestrictionReason.TooManyAttempts] = AccountRestriction.TooManyAttempts,
        };

    private static readonly IReadOnlyDictionary<TwoFactorRejectionReason, TwoFactorRejection> _rejectionsByReason =
        new Dictionary<TwoFactorRejectionReason, TwoFactorRejection>
        {
            [TwoFactorRejectionReason.WrongCode] = TwoFactorRejection.WrongCode,
            [TwoFactorRejectionReason.AttemptsExhausted] = TwoFactorRejection.AttemptsExhausted,
            [TwoFactorRejectionReason.CodeAlreadyUsed] = TwoFactorRejection.CodeAlreadyUsed,
            [TwoFactorRejectionReason.WrongPassword] = TwoFactorRejection.WrongPassword,
            [TwoFactorRejectionReason.AlreadyEnabled] = TwoFactorRejection.AlreadyEnabled,
            [TwoFactorRejectionReason.AlreadyDisabled] = TwoFactorRejection.AlreadyDisabled,
            [TwoFactorRejectionReason.GuestAccount] = TwoFactorRejection.GuestAccount,
        };

    private static readonly IReadOnlyDictionary<LoginCodeRejectionReason, LoginCodeRejection>
        _loginCodeRejectionsByReason = new Dictionary<LoginCodeRejectionReason, LoginCodeRejection>
        {
            [LoginCodeRejectionReason.WrongCode] = LoginCodeRejection.WrongCode,
            [LoginCodeRejectionReason.AttemptsExhausted] = LoginCodeRejection.AttemptsExhausted,
            [LoginCodeRejectionReason.CodeAlreadyUsed] = LoginCodeRejection.CodeAlreadyUsed,
        };

    private static readonly IReadOnlyDictionary<PasswordChangeRejectionReason, PasswordChangeRejection>
        _passwordChangeRejectionsByReason = new Dictionary<PasswordChangeRejectionReason, PasswordChangeRejection>
        {
            [PasswordChangeRejectionReason.WrongPassword] = PasswordChangeRejection.WrongPassword,
            [PasswordChangeRejectionReason.SamePassword] = PasswordChangeRejection.SamePassword,
            [PasswordChangeRejectionReason.PolicyNotMet] = PasswordChangeRejection.PolicyNotMet,
            [PasswordChangeRejectionReason.GuestAccount] = PasswordChangeRejection.GuestAccount,
        };

    private static readonly IReadOnlyDictionary<ContractEmailCodeNotSentReason, EmailCodeNotSentReason>
        _notSentReasonsByReason = new Dictionary<ContractEmailCodeNotSentReason, EmailCodeNotSentReason>
        {
            [ContractEmailCodeNotSentReason.TooSoon] = EmailCodeNotSentReason.TooSoon,
            [ContractEmailCodeNotSentReason.DeliveryFailed] = EmailCodeNotSentReason.DeliveryFailed,
        };

    public static Exception ToServiceCallException(Exception cause)
    {
        ArgumentNullException.ThrowIfNull(cause);

        Exception translated = cause switch
        {
            FaultException<InvalidCredentialsFault> => new InvalidCredentialsException(cause),
            FaultException<AccountRestrictedFault> restricted => ToRestrictedException(restricted),
            FaultException<TwoFactorRequiredFault> required => ToRequiredException(required),
            FaultException<TwoFactorRejectedFault> rejected => ToRejectedException(rejected),
            FaultException<LoginCodeRejectedFault> loginCodeRejected => ToLoginCodeRejectedException(loginCodeRejected),
            FaultException<InvalidVerificationFault> => new InvalidVerificationException(cause),
            FaultException<PasswordChangeRejectedFault> passwordChangeRejected => ToPasswordChangeRejectedException(passwordChangeRejected),
            FaultException<GuestEntryRejectedFault> guestEntryRejected => new GuestEntryRejectedException(guestEntryRejected.Detail.RetryAfterMinutes, cause),
            FaultException<EmailCodeNotSentFault> notSent => ToEmailCodeNotSentException(notSent),
            FaultException<OutdatedClientFault> outdated => ToOutdatedClientException(outdated),
            _ => ServiceFailureTranslator.ToServiceCallException(cause),
        };
        return translated;
    }

    public static PendingVerification ToPendingVerification(IssuedVerification verification)
    {
        ArgumentNullException.ThrowIfNull(verification);

        string verificationToken = verification.VerificationToken ?? string.Empty;
        return new PendingVerification(verificationToken, verification.ExpiresAt);
    }

    public static AuthenticatorSetup ToSetup(TwoFactorSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);

        string setupUri = setup.SetupUri ?? string.Empty;
        string manualEntryKey = setup.ManualEntryKey ?? string.Empty;
        string verificationToken = setup.VerificationToken ?? string.Empty;
        var pendingVerification = new PendingVerification(verificationToken, setup.ExpiresAt);
        return new AuthenticatorSetup(setupUri, manualEntryKey, pendingVerification);
    }

    public static AuthenticatorAnswer ToAnswer(PendingVerification pendingVerification, string authenticatorCode)
    {
        ArgumentNullException.ThrowIfNull(pendingVerification);
        ArgumentNullException.ThrowIfNull(authenticatorCode);

        var answer = new AuthenticatorAnswer
        {
            VerificationToken = pendingVerification.VerificationToken,
            AuthenticatorCode = authenticatorCode,
        };
        return answer;
    }

    public static EmailCodeAnswer ToEmailAnswer(PendingVerification pendingVerification, string emailCode)
    {
        ArgumentNullException.ThrowIfNull(pendingVerification);
        ArgumentNullException.ThrowIfNull(emailCode);

        var answer = new EmailCodeAnswer
        {
            VerificationToken = pendingVerification.VerificationToken,
            EmailCode = emailCode,
        };
        return answer;
    }

    private static AccountRestrictedException ToRestrictedException(FaultException<AccountRestrictedFault> restricted)
    {
        AccountRestrictedFault fault = restricted.Detail;
        AccountRestriction restriction = _restrictionsByReason.GetValueOrDefault(fault.Reason, NoRestriction);
        if (restriction == NoRestriction)
        {
            throw new ArgumentOutOfRangeException(nameof(restricted), fault.Reason, "Unsupported restriction reason.");
        }

        return new AccountRestrictedException(restriction, fault.LockMinutes, restricted)
        {
            SuspendedUntil = fault.SuspendedUntil,
        };
    }

    public static OutdatedClientException ToOutdatedClientException(FaultException<OutdatedClientFault> outdated)
    {
        ArgumentNullException.ThrowIfNull(outdated);

        string minimumVersion = outdated.Detail.MinimumVersion ?? string.Empty;
        return new OutdatedClientException(minimumVersion, outdated);
    }

    private static TwoFactorRequiredException ToRequiredException(FaultException<TwoFactorRequiredFault> required)
    {
        TwoFactorRequiredFault fault = required.Detail;
        string verificationToken = fault.VerificationToken ?? string.Empty;
        var pendingVerification = new PendingVerification(verificationToken, fault.ExpiresAt);
        return new TwoFactorRequiredException(pendingVerification, required);
    }

    private static TwoFactorRejectedException ToRejectedException(FaultException<TwoFactorRejectedFault> rejected)
    {
        TwoFactorRejectedFault fault = rejected.Detail;
        TwoFactorRejection rejection = _rejectionsByReason.GetValueOrDefault(fault.Reason, NoRejection);
        if (rejection == NoRejection)
        {
            throw new ArgumentOutOfRangeException(nameof(rejected), fault.Reason, "Unsupported second-factor rejection.");
        }

        return new TwoFactorRejectedException(rejection, fault.RemainingAttempts, rejected);
    }

    private static LoginCodeRejectedException ToLoginCodeRejectedException(
        FaultException<LoginCodeRejectedFault> rejected)
    {
        LoginCodeRejectedFault fault = rejected.Detail;
        LoginCodeRejection rejection = _loginCodeRejectionsByReason.GetValueOrDefault(fault.Reason, NoLoginCodeRejection);
        if (rejection == NoLoginCodeRejection)
        {
            throw new ArgumentOutOfRangeException(nameof(rejected), fault.Reason, "Unsupported login code rejection.");
        }

        return new LoginCodeRejectedException(rejection, fault.RemainingAttempts, rejected);
    }

    private static PasswordChangeRejectedException ToPasswordChangeRejectedException(
        FaultException<PasswordChangeRejectedFault> rejected)
    {
        PasswordChangeRejectedFault fault = rejected.Detail;
        PasswordChangeRejection rejection = _passwordChangeRejectionsByReason.GetValueOrDefault(
            fault.Reason,
            NoPasswordChangeRejection);
        if (rejection == NoPasswordChangeRejection)
        {
            throw new ArgumentOutOfRangeException(
                nameof(rejected),
                fault.Reason,
                "Unsupported password-change rejection.");
        }

        return new PasswordChangeRejectedException(rejection, rejected);
    }

    private static EmailCodeNotSentException ToEmailCodeNotSentException(FaultException<EmailCodeNotSentFault> notSent)
    {
        EmailCodeNotSentFault fault = notSent.Detail;
        EmailCodeNotSentReason reason = _notSentReasonsByReason.GetValueOrDefault(fault.Reason, NoNotSentReason);
        if (reason == NoNotSentReason)
        {
            throw new ArgumentOutOfRangeException(nameof(notSent), fault.Reason, "Unsupported email code failure.");
        }

        var retryDelay = TimeSpan.FromSeconds(fault.RetryAfterSeconds);
        return new EmailCodeNotSentException(reason, retryDelay, notSent);
    }
}
