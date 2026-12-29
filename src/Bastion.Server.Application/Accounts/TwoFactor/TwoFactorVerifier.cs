using System;
using System.Collections.Generic;
using Bastion.Domain.Accounts;
using Bastion.Domain.Auditing;
using Bastion.Domain.Common;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Security;
using log4net;

namespace Bastion.Server.Application.Accounts.TwoFactor;

public sealed class TwoFactorVerifier : ITwoFactorVerifier
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(TwoFactorVerifier));

    private readonly IUnitOfWork _unitOfWork;
    private readonly ISessionTokenGenerator _tokenGenerator;
    private readonly ITwoFactorProvider _twoFactorProvider;

    public TwoFactorVerifier(
        IUnitOfWork unitOfWork,
        ISessionTokenGenerator tokenGenerator,
        ITwoFactorProvider twoFactorProvider)
    {
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(tokenGenerator);
        ArgumentNullException.ThrowIfNull(twoFactorProvider);

        _unitOfWork = unitOfWork;
        _tokenGenerator = tokenGenerator;
        _twoFactorProvider = twoFactorProvider;
    }

    public AuthenticatorSetup StartSetup(Account account, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(account);

        AuthenticatorKey key = _twoFactorProvider.CreateKey(account.Nickname);
        account.StartTwoFactorSetup(key.StoredSecret);
        PendingVerification pendingVerification = Start(account, now);
        return new AuthenticatorSetup(key.SetupUri, key.ManualEntryKey, pendingVerification);
    }

    public PendingVerification Start(Account account, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(account);

        InvalidatePendingVerifications(account.AccountId);
        GeneratedToken verificationToken = _tokenGenerator.Generate();
        DateTime expiresAt = now + VerificationCodePolicy.TwoFactorValidity;
        var verificationCode = new VerificationCode(
            account.AccountId,
            VerificationPurpose.TwoFactor,
            verificationToken.TokenHash,
            now,
            expiresAt);
        _unitOfWork.VerificationCodes.Add(verificationCode);
        _unitOfWork.SaveChanges();
        _logger.Info($"Authenticator code requested. AccountId={account.AccountId}");
        return new PendingVerification(verificationToken.Token, expiresAt);
    }

    public Lookup<VerificationCode> FindPending(string verificationToken)
    {
        ArgumentNullException.ThrowIfNull(verificationToken);

        byte[] tokenHash = _tokenGenerator.Hash(verificationToken);
        return _unitOfWork.VerificationCodes.FindPending(tokenHash, VerificationPurpose.TwoFactor);
    }

    public Account Verify(VerificationAnswer answer, ClientConnection connection, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(answer);
        ArgumentNullException.ThrowIfNull(connection);

        VerificationCode verificationCode = GetPending(answer.VerificationToken);
        Account account = FindAccount(verificationCode.AccountId);
        var attempt = new AccessAttempt(account.Nickname, connection, now);
        if (!verificationCode.IsUsableAt(attempt.OccurredAt))
        {
            verificationCode.Invalidate();
            RecordFailure(AccessLogResult.TwoFactorFailed, attempt, account.AccountId);
            throw new InvalidVerificationException();
        }

        if (account.IsLockedAt(attempt.OccurredAt))
        {
            verificationCode.Invalidate();
            RecordFailure(AccessLogResult.AccountLocked, attempt, account.AccountId);
            throw AccountRestrictedException.ForLockedAccount(account, attempt.OccurredAt);
        }

        byte[] storedSecret = account.GetTwoFactorSecret();
        long timeStep = _twoFactorProvider.FindMatchingTimeStep(storedSecret, answer.AuthenticatorCode, attempt.OccurredAt);
        if (timeStep == ITwoFactorProvider.NoMatchingTimeStep)
        {
            int remainingAttempts = CountFailedCode(verificationCode, account, attempt);
            throw new AuthenticatorCodeRejectedException(AuthenticatorCodeRejection.WrongCode, remainingAttempts);
        }

        if (account.IsTimeStepUsed(timeStep))
        {
            int remainingAttempts = CountFailedCode(verificationCode, account, attempt);
            throw new AuthenticatorCodeRejectedException(AuthenticatorCodeRejection.CodeAlreadyUsed, remainingAttempts);
        }

        verificationCode.MarkUsed();
        account.RecordTwoFactorStep(timeStep);
        return account;
    }

    private void InvalidatePendingVerifications(int accountId)
    {
        IReadOnlyList<VerificationCode> pendingCodes =
            _unitOfWork.VerificationCodes.ListPending(accountId, VerificationPurpose.TwoFactor);
        foreach (VerificationCode pendingCode in pendingCodes)
        {
            pendingCode.Invalidate();
        }
    }

    private VerificationCode GetPending(string verificationToken)
    {
        Lookup<VerificationCode> foundVerification = FindPending(verificationToken);
        if (!foundVerification.IsFound)
        {
            throw new InvalidVerificationException();
        }

        return foundVerification.GetValue();
    }

    private Account FindAccount(int accountId)
    {
        Lookup<Account> foundAccount = _unitOfWork.Accounts.FindById(accountId);
        return foundAccount.GetValue();
    }

    private int CountFailedCode(VerificationCode verificationCode, Account account, AccessAttempt attempt)
    {
        verificationCode.RecordFailedAttempt();
        int remainingAttempts = verificationCode.GetRemainingAttempts();
        bool isFailureCounted = account.RecordFailedTwoFactorCode(attempt.OccurredAt);
        bool isLocked = account.IsLockedAt(attempt.OccurredAt);
        if (isLocked && remainingAttempts > 0)
        {
            verificationCode.Invalidate();
        }

        SaveFailedCode(isFailureCounted || remainingAttempts == 0, attempt, account.AccountId);
        if (isLocked)
        {
            throw AccountRestrictedException.ForLockedAccount(account, attempt.OccurredAt);
        }

        if (remainingAttempts == 0)
        {
            throw new AuthenticatorCodeRejectedException(AuthenticatorCodeRejection.AttemptsExhausted);
        }

        return remainingAttempts;
    }

    private void SaveFailedCode(bool isRecorded, AccessAttempt attempt, int accountId)
    {
        if (isRecorded)
        {
            RecordFailure(AccessLogResult.TwoFactorFailed, attempt, accountId);
            return;
        }

        _unitOfWork.SaveChanges();
    }

    private void RecordFailure(AccessLogResult result, AccessAttempt attempt, int accountId)
    {
        var accessLog = new AccessLog(result, attempt, accountId);
        _unitOfWork.AccessLogs.Add(accessLog);
        _unitOfWork.SaveChanges();
        _logger.Warn($"Authenticator code not accepted. Result={result}; AccountId={accountId}");
    }
}
