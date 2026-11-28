using System;
using System.Collections.Generic;
using Bastion.Contracts.Accounts;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Host.Common;
using CoreWCF;

namespace Bastion.Server.Host.Accounts;

public static class TwoFactorTranslator
{
    private const TwoFactorRejectionReason NoReason = (TwoFactorRejectionReason)(-1);

    private static readonly IReadOnlyDictionary<TwoFactorRejection, TwoFactorRejectionReason> _reasonsByRejection =
        new Dictionary<TwoFactorRejection, TwoFactorRejectionReason>
        {
            [TwoFactorRejection.WrongCode] = TwoFactorRejectionReason.WrongCode,
            [TwoFactorRejection.AttemptsExhausted] = TwoFactorRejectionReason.AttemptsExhausted,
            [TwoFactorRejection.CodeAlreadyUsed] = TwoFactorRejectionReason.CodeAlreadyUsed,
            [TwoFactorRejection.WrongPassword] = TwoFactorRejectionReason.WrongPassword,
            [TwoFactorRejection.AlreadyEnabled] = TwoFactorRejectionReason.AlreadyEnabled,
            [TwoFactorRejection.AlreadyDisabled] = TwoFactorRejectionReason.AlreadyDisabled,
        };

    public static VerificationAnswer RequireAnswer(AuthenticatorAnswer? answer)
    {
        if (answer is null)
        {
            var missingAnswer = new InvalidVerificationException();
            throw ToFault(missingAnswer);
        }

        string verificationToken = answer.VerificationToken ?? string.Empty;
        string authenticatorCode = answer.AuthenticatorCode ?? string.Empty;
        return new VerificationAnswer(verificationToken, authenticatorCode);
    }

    public static SessionAttempt ToSessionAttempt(string sessionToken, string ipAddress, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(ipAddress);

        var connection = new ClientConnection(ipAddress, string.Empty, string.Empty);
        return new SessionAttempt(sessionToken, connection, now);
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
            RemainingAttempts = rejection.RemainingAttempts,
        };
        return FaultExceptionFactory.Create(fault, rejection);
    }

    public static FaultException<InvalidVerificationFault> ToFault(InvalidVerificationException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        var fault = new InvalidVerificationFault();
        return FaultExceptionFactory.Create(fault, rejection);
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
}
