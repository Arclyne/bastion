using System;
using System.ServiceModel;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Accounts.Login;
using Bastion.Contracts.Accounts;
using Bastion.Contracts.Accounts.Login;
using Bastion.Contracts.Accounts.TwoFactor;
using Xunit;
using AnswerSummary = (string? VerificationToken, string? EmailCode);
using ContractEmailCodeNotSentReason = Bastion.Contracts.Accounts.EmailCodeNotSentReason;

namespace Bastion.Client.Tests.Accounts;

public sealed class TestAccountContractTranslator
{
    private const int TwoAttemptsLeft = 2;
    private const int RetryAfterMinutes = 42;
    private const string VerificationToken = "verification-token";
    private const string EmailCode = "482913";

    private static readonly DateTime _verificationExpiry = new(2026, 12, 24, 18, 5, 0, DateTimeKind.Utc);
    private static readonly PendingVerification _pendingVerification = new(VerificationToken, _verificationExpiry);

    [Fact]
    public void ToServiceCallException_LoginCodeRejectedFault_KeepsTheRemainingAttempts()
    {
        var fault = new LoginCodeRejectedFault
        {
            Reason = LoginCodeRejectionReason.WrongCode,
            RemainingAttempts = TwoAttemptsLeft,
        };
        var failure = new FaultException<LoginCodeRejectedFault>(fault);

        Exception translated = AccountContractTranslator.ToServiceCallException(failure);

        var rejected = translated as LoginCodeRejectedException;
        Assert.Equal(TwoAttemptsLeft, rejected?.RemainingAttempts);
    }

    [Fact]
    public void ToServiceCallException_GuestEntryRejectedFault_KeepsTheMinutesToWait()
    {
        var fault = new GuestEntryRejectedFault { RetryAfterMinutes = RetryAfterMinutes };
        var failure = new FaultException<GuestEntryRejectedFault>(fault);

        Exception translated = AccountContractTranslator.ToServiceCallException(failure);

        var rejected = translated as GuestEntryRejectedException;
        Assert.Equal(RetryAfterMinutes, rejected?.RetryAfterMinutes);
    }

    [Fact]
    public void ToServiceCallException_EmailCodeNotSentFault_KeepsTheOriginalFault()
    {
        var fault = new EmailCodeNotSentFault { Reason = ContractEmailCodeNotSentReason.DeliveryFailed };
        var failure = new FaultException<EmailCodeNotSentFault>(fault);

        Exception translated = AccountContractTranslator.ToServiceCallException(failure);

        Assert.Same(failure, translated.InnerException);
    }

    [Fact]
    public void ToEmailAnswer_NullPendingVerification_ThrowsArgumentNullException()
    {
        Action toEmailAnswer = () => AccountContractTranslator.ToEmailAnswer(null!, EmailCode);

        Assert.Throws<ArgumentNullException>("pendingVerification", toEmailAnswer);
    }

    [Fact]
    public void ToEmailAnswer_NullEmailCode_ThrowsArgumentNullException()
    {
        Action toEmailAnswer = () => AccountContractTranslator.ToEmailAnswer(_pendingVerification, null!);

        Assert.Throws<ArgumentNullException>("emailCode", toEmailAnswer);
    }

    [Fact]
    public void ToEmailAnswer_AnyCode_KeepsTheTokenAndTheCode()
    {
        AnswerSummary expected = (VerificationToken, EmailCode);

        EmailCodeAnswer answer = AccountContractTranslator.ToEmailAnswer(_pendingVerification, EmailCode);

        Assert.Equal(expected, (answer.VerificationToken, answer.EmailCode));
    }

    private static FaultException<TwoFactorRejectedFault> CreateTwoFactorRejectedFault(TwoFactorRejectionReason reason)
    {
        var fault = new TwoFactorRejectedFault { Reason = reason };
        return new FaultException<TwoFactorRejectedFault>(fault);
    }

    private static FaultException<LoginCodeRejectedFault> CreateLoginCodeRejectedFault(LoginCodeRejectionReason reason)
    {
        var fault = new LoginCodeRejectedFault { Reason = reason };
        return new FaultException<LoginCodeRejectedFault>(fault);
    }
}
