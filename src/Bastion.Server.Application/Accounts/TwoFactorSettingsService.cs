using System;
using Bastion.Domain.Accounts;
using Bastion.Domain.Auditing;
using Bastion.Domain.Common;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Sessions;
using log4net;

namespace Bastion.Server.Application.Accounts;

/// <inheritdoc/>
public sealed class TwoFactorSettingsService : ITwoFactorSettingsService
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(TwoFactorSettingsService));

    private readonly IUnitOfWork _unitOfWork;
    private readonly ISessionVerifier _sessionVerifier;
    private readonly AccountSecurity _security;

    public TwoFactorSettingsService(IUnitOfWork unitOfWork, ISessionVerifier sessionVerifier, AccountSecurity security)
    {
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(sessionVerifier);
        ArgumentNullException.ThrowIfNull(security);

        _unitOfWork = unitOfWork;
        _sessionVerifier = sessionVerifier;
        _security = security;
    }

    /// <inheritdoc/>
    public bool IsTwoFactorEnabled(string sessionToken, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        ConnectedPlayer player = _sessionVerifier.VerifyRegistered(sessionToken, now);
        Account account = FindAccount(player.AccountId);
        return account.IsTwoFactorEnabled;
    }

    /// <inheritdoc/>
    public AuthenticatorSetup StartEnablingTwoFactor(SessionAttempt attempt, string password)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(password);

        ConnectedPlayer player = _sessionVerifier.VerifyRegistered(attempt.SessionToken, attempt.OccurredAt);
        Account account = FindAccount(player.AccountId);
        if (account.IsTwoFactorEnabled)
        {
            throw new TwoFactorRejectedException(TwoFactorRejection.AlreadyEnabled);
        }

        AccessAttempt accessAttempt = ToAccessAttempt(player.Nickname, attempt);
        RequirePassword(account, accessAttempt, password);
        return _security.TwoFactorVerifier.StartSetup(account, attempt.OccurredAt);
    }

    /// <inheritdoc/>
    public void CompleteEnablingTwoFactor(SessionAttempt attempt, VerificationAnswer answer)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(answer);

        Account account = VerifyOwnCode(attempt, answer);
        account.EnableTwoFactor();
        AccessAttempt accessAttempt = ToAccessAttempt(account.Nickname, attempt);
        RecordAccessLog(AccessLogResult.TwoFactorEnabled, accessAttempt, account.AccountId);
    }

    /// <inheritdoc/>
    public void AbandonEnablingTwoFactor(SessionAttempt attempt, string verificationToken)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(verificationToken);

        ConnectedPlayer player = _sessionVerifier.VerifyRegistered(attempt.SessionToken, attempt.OccurredAt);
        InvalidateOwnVerification(player, verificationToken);
        Account account = FindAccount(player.AccountId);
        account.CancelTwoFactorSetup();
        _unitOfWork.SaveChanges();
    }

    /// <inheritdoc/>
    public PendingVerification StartDisablingTwoFactor(SessionAttempt attempt, string password)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(password);

        ConnectedPlayer player = _sessionVerifier.VerifyRegistered(attempt.SessionToken, attempt.OccurredAt);
        Account account = FindAccount(player.AccountId);
        if (!account.IsTwoFactorEnabled)
        {
            throw new TwoFactorRejectedException(TwoFactorRejection.AlreadyDisabled);
        }

        AccessAttempt accessAttempt = ToAccessAttempt(player.Nickname, attempt);
        RequirePassword(account, accessAttempt, password);
        return _security.TwoFactorVerifier.Start(account, attempt.OccurredAt);
    }

    /// <inheritdoc/>
    public void CompleteDisablingTwoFactor(SessionAttempt attempt, VerificationAnswer answer)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(answer);

        Account account = VerifyOwnCode(attempt, answer);
        account.DisableTwoFactor();
        AccessAttempt accessAttempt = ToAccessAttempt(account.Nickname, attempt);
        RecordAccessLog(AccessLogResult.TwoFactorDisabled, accessAttempt, account.AccountId);
    }

    /// <inheritdoc/>
    public void AbandonDisablingTwoFactor(SessionAttempt attempt, string verificationToken)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(verificationToken);

        ConnectedPlayer player = _sessionVerifier.VerifyRegistered(attempt.SessionToken, attempt.OccurredAt);
        InvalidateOwnVerification(player, verificationToken);
        _unitOfWork.SaveChanges();
    }

    private Account FindAccount(int accountId)
    {
        Lookup<Account> foundAccount = _unitOfWork.Accounts.FindById(accountId);
        return foundAccount.GetValue();
    }

    private static AccessAttempt ToAccessAttempt(string nickname, SessionAttempt attempt)
    {
        return new AccessAttempt(nickname, attempt.Connection, attempt.OccurredAt);
    }

    private void RequirePassword(Account account, AccessAttempt attempt, string password)
    {
        if (account.IsLockedAt(attempt.OccurredAt))
        {
            RecordAccessLog(AccessLogResult.AccountLocked, attempt, account.AccountId);
            throw LockRestrictionFactory.Create(account, attempt.OccurredAt);
        }

        if (!_security.PasswordHasher.IsPasswordCorrect(password, account.PasswordHash, account.PasswordSalt))
        {
            throw RejectPassword(account, attempt);
        }
    }

    private Exception RejectPassword(Account account, AccessAttempt attempt)
    {
        account.RecordFailedLogin(attempt.OccurredAt);
        RecordAccessLog(AccessLogResult.WrongPassword, attempt, account.AccountId);
        if (account.IsLockedAt(attempt.OccurredAt))
        {
            return LockRestrictionFactory.Create(account, attempt.OccurredAt);
        }

        return new TwoFactorRejectedException(TwoFactorRejection.WrongPassword);
    }

    private Account VerifyOwnCode(SessionAttempt attempt, VerificationAnswer answer)
    {
        ConnectedPlayer player = _sessionVerifier.VerifyRegistered(attempt.SessionToken, attempt.OccurredAt);
        RequireOwnVerification(player, answer.VerificationToken);
        return _security.TwoFactorVerifier.Verify(answer, attempt.Connection, attempt.OccurredAt);
    }

    private void RequireOwnVerification(ConnectedPlayer player, string verificationToken)
    {
        Lookup<VerificationCode> foundVerification = _security.TwoFactorVerifier.FindPending(verificationToken);
        if (!foundVerification.IsFound)
        {
            throw new InvalidVerificationException();
        }

        VerificationCode verificationCode = foundVerification.GetValue();
        if (verificationCode.AccountId != player.AccountId)
        {
            throw new InvalidVerificationException();
        }
    }

    private void InvalidateOwnVerification(ConnectedPlayer player, string verificationToken)
    {
        Lookup<VerificationCode> foundVerification = _security.TwoFactorVerifier.FindPending(verificationToken);
        if (!foundVerification.IsFound)
        {
            return;
        }

        VerificationCode verificationCode = foundVerification.GetValue();
        if (verificationCode.AccountId != player.AccountId)
        {
            return;
        }

        verificationCode.Invalidate();
    }

    private void RecordAccessLog(AccessLogResult result, AccessAttempt attempt, int accountId)
    {
        var accessLog = new AccessLog(result, attempt, accountId);
        _unitOfWork.AccessLogs.Add(accessLog);
        _unitOfWork.SaveChanges();
        string message = $"Second factor change processed. Result={result}; AccountId={accountId}";
        bool isChangeApplied = result == AccessLogResult.TwoFactorEnabled || result == AccessLogResult.TwoFactorDisabled;
        if (isChangeApplied)
        {
            _logger.Info(message);
            return;
        }

        _logger.Warn(message);
    }
}
