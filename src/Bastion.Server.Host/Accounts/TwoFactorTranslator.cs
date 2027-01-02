using System;
using System.Collections.Generic;
using Bastion.Contracts.Accounts;
using Bastion.Contracts.Accounts.Login;
using Bastion.Contracts.Accounts.TwoFactor;
using Bastion.Server.Application.Accounts.Login;
using Bastion.Server.Application.Accounts.TwoFactor;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Common;
using CoreWCF;
using ContractEmailCodeNotSentReason = Bastion.Contracts.Accounts.EmailCodeNotSentReason;
using DomainEmailCodeNotSentReason = Bastion.Server.Application.Accounts.TwoFactor.EmailCodeNotSentReason;

namespace Bastion.Server.Host.Accounts;

public static class TwoFactorTranslator
{
    private const TwoFactorRejectionReason NoReason = (TwoFactorRejectionReason)(-1);

    private static readonly IReadOnlyDictionary<TwoFactorRejection, TwoFactorRejectionReason> _reasonsByRejection =
        new Dictionary<TwoFactorRejection, TwoFactorRejectionReason>
        {
            [TwoFactorRejection.WrongPassword] = TwoFactorRejectionReason.WrongPassword,
            [TwoFactorRejection.AlreadyEnabled] = TwoFactorRejectionReason.AlreadyEnabled,
            [TwoFactorRejection.AlreadyDisabled] = TwoFactorRejectionReason.AlreadyDisabled,
        };

    public static VerificationAnswer RequireAnswer(AuthenticatorAnswer? answer)
    {
        if (answer is null)
        {
            throw CreateMissingVerificationFault();
        }

        return ToVerificationAnswer(answer.VerificationToken, answer.AuthenticatorCode);
    }

    public static VerificationAnswer RequireEmailAnswer(EmailCodeAnswer? answer)
    {
        if (answer is null)
        {
            throw CreateMissingVerificationFault();
        }

        return ToVerificationAnswer(answer.VerificationToken, answer.EmailCode);
    }

    public static string RequireVerificationToken(string? verificationToken)
    {
        if (verificationToken is null)
        {
            throw CreateMissingVerificationFault();
        }

        return verificationToken;
    }

    public static FaultException<InvalidVerificationFault> CreateMissingVerificationFault()
    {
        var missingVerification = new InvalidVerificationException();
        return ToFault(missingVerification);
    }

    public static IssuedVerification ToIssuedVerification(PendingVerification pendingVerification)
    {
        ArgumentNullException.ThrowIfNull(pendingVerification);

        var issuedVerification = new IssuedVerification
        {
            VerificationToken = pendingVerification.VerificationToken,
            ExpiresAt = pendingVerification.ExpiresAt,
        };
        return issuedVerification;
    }

    public static TwoFactorSetup ToSetup(AuthenticatorSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);

        PendingVerification pendingVerification = setup.PendingVerification;
        var twoFactorSetup = new TwoFactorSetup
        {
            SetupUri = setup.SetupUri,
            ManualEntryKey = setup.ManualEntryKey,
            VerificationToken = pendingVerification.VerificationToken,
            ExpiresAt = pendingVerification.ExpiresAt,
        };
        return twoFactorSetup;
    }

    public static FaultException<TwoFactorRequiredFault> ToFault(TwoFactorRequiredException requirement)
    {
        ArgumentNullException.ThrowIfNull(requirement);

        PendingVerification pendingVerification = requirement.PendingVerification;
        var fault = new TwoFactorRequiredFault
        {
            VerificationToken = pendingVerification.VerificationToken,
            ExpiresAt = pendingVerification.ExpiresAt,
        };
        return FaultExceptionFactory.Create(fault, requirement);
    }

    public static FaultException<TwoFactorRejectedFault> ToFault(TwoFactorRejectedException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        TwoFactorRejectionReason reason = ToReason(rejection.Rejection);
        var fault = new TwoFactorRejectedFault
        {
            Reason = reason,
        };
        return FaultExceptionFactory.Create(fault, rejection);
    }

    public static FaultException<TwoFactorRejectedFault> ToFault(TwoFactorCodeRejectedException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        TwoFactorRejectionReason reason = ToReason(rejection.Rejection);
        var fault = new TwoFactorRejectedFault
        {
            Reason = reason,
            RemainingAttempts = rejection.RemainingAttempts,
        };
        return FaultExceptionFactory.Create(fault, rejection);
    }

    public static FaultException<TwoFactorRejectedFault> ToFault(GuestAccountException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        var fault = new TwoFactorRejectedFault
        {
            Reason = TwoFactorRejectionReason.GuestAccount,
        };
        return FaultExceptionFactory.Create(fault, rejection);
    }

    public static FaultException<InvalidVerificationFault> ToFault(InvalidVerificationException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        var fault = new InvalidVerificationFault();
        return FaultExceptionFactory.Create(fault, rejection);
    }

    public static FaultException<EmailCodeNotSentFault> ToFault(EmailCodeNotSentException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        ContractEmailCodeNotSentReason reason = ToReason(rejection.Reason);
        var fault = new EmailCodeNotSentFault
        {
            Reason = reason,
            RetryAfterSeconds = rejection.RemainingSeconds,
        };
        return FaultExceptionFactory.Create(fault, rejection);
    }

    private static VerificationAnswer ToVerificationAnswer(string? verificationToken, string? code)
    {
        string enteredToken = verificationToken ?? string.Empty;
        string enteredCode = code ?? string.Empty;
        return new VerificationAnswer(enteredToken, enteredCode);
    }

    private static TwoFactorRejectionReason ToReason(TwoFactorRejection rejection)
    {
        TwoFactorRejectionReason reason = _reasonsByRejection.GetValueOrDefault(rejection, NoReason);
        if (reason == NoReason)
        {
            throw new ArgumentOutOfRangeException(nameof(rejection), rejection, "Unsupported second-factor rejection.");
        }

        return reason;
    }

    private static TwoFactorRejectionReason ToReason(TwoFactorCodeRejection rejection)
    {
        return rejection switch
        {
            TwoFactorCodeRejection.WrongCode => TwoFactorRejectionReason.WrongCode,
            TwoFactorCodeRejection.AttemptsExhausted => TwoFactorRejectionReason.AttemptsExhausted,
            TwoFactorCodeRejection.CodeAlreadyUsed => TwoFactorRejectionReason.CodeAlreadyUsed,
            _ => throw new ArgumentOutOfRangeException(nameof(rejection), rejection, "Unsupported second factor code rejection."),
        };
    }

    private static ContractEmailCodeNotSentReason ToReason(DomainEmailCodeNotSentReason reason)
    {
        return reason switch
        {
            DomainEmailCodeNotSentReason.TooSoon => ContractEmailCodeNotSentReason.TooSoon,
            DomainEmailCodeNotSentReason.DeliveryFailed => ContractEmailCodeNotSentReason.DeliveryFailed,
            _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unsupported email code failure."),
        };
    }
}
