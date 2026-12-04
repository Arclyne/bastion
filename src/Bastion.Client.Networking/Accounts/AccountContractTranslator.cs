using System;
using System.Collections.Generic;
using System.ServiceModel;
using Bastion.Client.Networking.Channels;
using Bastion.Contracts.Accounts;

namespace Bastion.Client.Networking.Accounts;

public static class AccountContractTranslator
{
    private const AccountRestriction NoRestriction = (AccountRestriction)(-1);
    private const TwoFactorRejection NoRejection = (TwoFactorRejection)(-1);
    private const LoginCodeRejection NoLoginCodeRejection = (LoginCodeRejection)(-1);
    private const PasswordChangeRejection NoPasswordChangeRejection = (PasswordChangeRejection)(-1);

    private static readonly IReadOnlyDictionary<RestrictionReason, AccountRestriction> _restrictionsByReason =
        new Dictionary<RestrictionReason, AccountRestriction>
        {
            [RestrictionReason.Locked] = AccountRestriction.Locked,
            [RestrictionReason.Pending] = AccountRestriction.Pending,
            [RestrictionReason.Suspended] = AccountRestriction.Suspended,
            [RestrictionReason.Banned] = AccountRestriction.Banned,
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

    public static Exception ToServiceCallException(Exception cause)
    {
        ArgumentNullException.ThrowIfNull(cause);

        if (cause is FaultException<InvalidCredentialsFault>)
        {
            return new InvalidCredentialsException(cause);
        }

        if (cause is FaultException<AccountRestrictedFault> restricted)
        {
            return ToRestrictedException(restricted);
        }

        if (cause is FaultException<TwoFactorRequiredFault> required)
        {
            return ToRequiredException(required);
        }

        if (cause is FaultException<TwoFactorRejectedFault> rejected)
        {
            return ToRejectedException(rejected);
        }

        if (cause is FaultException<LoginCodeRejectedFault> loginCodeRejected)
        {
            return ToLoginCodeRejectedException(loginCodeRejected);
        }

        if (cause is FaultException<InvalidVerificationFault>)
        {
            return new InvalidVerificationException(cause);
        }

        if (cause is FaultException<PasswordChangeRejectedFault> passwordChangeRejected)
        {
            return ToPasswordChangeRejectedException(passwordChangeRejected);
        }

        if (cause is FaultException<GuestEntryRejectedFault> guestEntryRejected)
        {
            return new GuestEntryRejectedException(guestEntryRejected.Detail.RetryAfterMinutes, cause);
        }

        return ServiceFailureTranslator.ToServiceCallException(cause);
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

    private static AccountRestrictedException ToRestrictedException(FaultException<AccountRestrictedFault> restricted)
    {
        AccountRestrictedFault fault = restricted.Detail;
        AccountRestriction restriction = _restrictionsByReason.GetValueOrDefault(fault.Reason, NoRestriction);
        if (restriction == NoRestriction)
        {
            throw new ArgumentOutOfRangeException(nameof(restricted), fault.Reason, "Unsupported restriction reason.");
        }

        return new AccountRestrictedException(restriction, fault.LockMinutes, restricted);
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
}
