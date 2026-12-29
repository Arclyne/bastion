using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Accounts;
using Bastion.Domain.Auditing;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Security;
using Bastion.Server.Application.Sessions;
using log4net;

namespace Bastion.Server.Application.Accounts.Passwords;

public sealed class PasswordVerifier : IPasswordVerifier
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(PasswordVerifier));

    private readonly IUnitOfWork _unitOfWork;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ISessionChannelCloser _sessionChannelCloser;

    public PasswordVerifier(
        IUnitOfWork unitOfWork,
        IPasswordHasher passwordHasher,
        ISessionChannelCloser sessionChannelCloser)
    {
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(passwordHasher);
        ArgumentNullException.ThrowIfNull(sessionChannelCloser);

        _unitOfWork = unitOfWork;
        _passwordHasher = passwordHasher;
        _sessionChannelCloser = sessionChannelCloser;
    }

    public bool CheckPassword(Account account, PasswordAttempt attempt)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(attempt);

        DateTime now = attempt.Access.OccurredAt;
        if (account.IsLockedAt(now))
        {
            RecordAccessLog(AccessLogResult.AccountLocked, attempt.Access, account.AccountId);
            throw AccountRestrictedException.ForLockedAccount(account, now);
        }

        bool isPasswordCorrect = _passwordHasher.IsPasswordCorrect(
            attempt.Password,
            account.PasswordHash,
            account.PasswordSalt);
        Func<PasswordVerdict> settleAttempt = () => SettleAttempt(account, attempt, isPasswordCorrect);
        PasswordVerdict verdict = _unitOfWork.RunInTransaction(settleAttempt);
        if (verdict == PasswordVerdict.LockStarted && attempt.Use == PasswordUse.AccountSettings)
        {
            _sessionChannelCloser.CloseAccountChannels(account.AccountId);
        }

        RequireUnlockedAccount(verdict, account, now);
        return verdict == PasswordVerdict.Accepted;
    }

    private PasswordVerdict SettleAttempt(Account account, PasswordAttempt attempt, bool isPasswordCorrect)
    {
        _unitOfWork.Accounts.LockAndReload(account);
        if (account.IsLockedAt(attempt.Access.OccurredAt))
        {
            RecordAccessLog(AccessLogResult.AccountLocked, attempt.Access, account.AccountId);
            return PasswordVerdict.AccountLocked;
        }

        if (!isPasswordCorrect)
        {
            return CountWrongPassword(account, attempt);
        }

        ClearFailures(account, attempt.Use);
        return PasswordVerdict.Accepted;
    }

    private void ClearFailures(Account account, PasswordUse use)
    {
        if (use != PasswordUse.LogIn || account.IsTwoFactorEnabled)
        {
            return;
        }

        account.RecordSuccessfulLogin();
        _unitOfWork.SaveChanges();
    }

    private PasswordVerdict CountWrongPassword(Account account, PasswordAttempt attempt)
    {
        DateTime now = attempt.Access.OccurredAt;
        account.RecordFailedLogin(now);
        bool isLockStarted = account.IsLockedAt(now);
        if (isLockStarted && attempt.Use == PasswordUse.AccountSettings)
        {
            CloseActiveSessions(account.AccountId, now);
        }

        RecordAccessLog(AccessLogResult.WrongPassword, attempt.Access, account.AccountId);
        if (isLockStarted)
        {
            return PasswordVerdict.LockStarted;
        }

        return PasswordVerdict.WrongPassword;
    }

    private void CloseActiveSessions(int accountId, DateTime now)
    {
        IReadOnlyList<Session> openSessions = _unitOfWork.Sessions.ListOpen(accountId);
        IEnumerable<Session> activeSessions = openSessions
            .Where(session => session.IsActiveAt(now));
        foreach (Session session in activeSessions)
        {
            session.Close(SessionCloseReason.CredentialsChanged, now);
        }
    }

    private static void RequireUnlockedAccount(PasswordVerdict verdict, Account account, DateTime now)
    {
        if (verdict == PasswordVerdict.AccountLocked)
        {
            throw AccountRestrictedException.ForLockedAccount(account, now);
        }

        if (verdict == PasswordVerdict.LockStarted)
        {
            throw AccountRestrictedException.ForLockStarted(account, now);
        }
    }

    private void RecordAccessLog(AccessLogResult result, AccessAttempt attempt, int accountId)
    {
        var accessLog = new AccessLog(result, attempt, accountId);
        _unitOfWork.AccessLogs.Add(accessLog);
        _unitOfWork.SaveChanges();
        _logger.Warn($"Password not accepted. Result={result}; AccountId={accountId}");
    }
}
