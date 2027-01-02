using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Accounts;
using Bastion.Domain.Auditing;
using Bastion.Domain.Common;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Mail;
using Bastion.Server.Application.Security;
using Bastion.Server.Application.Sessions;
using log4net;

namespace Bastion.Server.Application.Accounts.Passwords;

/// <inheritdoc/>
public sealed class PasswordChangeService : IPasswordChangeService
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(PasswordChangeService));

    private readonly IUnitOfWork _unitOfWork;
    private readonly ISessionVerifier _sessionVerifier;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IPasswordVerifier _passwordVerifier;
    private readonly ISessionTokenGenerator _tokenGenerator;
    private readonly ISessionChannelCloser _sessionChannelCloser;
    private readonly IAccountNoticeSender _noticeSender;

    public PasswordChangeService(
        IUnitOfWork unitOfWork,
        ISessionVerifier sessionVerifier,
        IPasswordHasher passwordHasher,
        IPasswordVerifier passwordVerifier,
        ISessionTokenGenerator tokenGenerator,
        ISessionChannelCloser sessionChannelCloser,
        IAccountNoticeSender noticeSender)
    {
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(sessionVerifier);
        ArgumentNullException.ThrowIfNull(passwordHasher);
        ArgumentNullException.ThrowIfNull(passwordVerifier);
        ArgumentNullException.ThrowIfNull(tokenGenerator);
        ArgumentNullException.ThrowIfNull(sessionChannelCloser);
        ArgumentNullException.ThrowIfNull(noticeSender);

        _unitOfWork = unitOfWork;
        _sessionVerifier = sessionVerifier;
        _passwordHasher = passwordHasher;
        _passwordVerifier = passwordVerifier;
        _tokenGenerator = tokenGenerator;
        _sessionChannelCloser = sessionChannelCloser;
        _noticeSender = noticeSender;
    }

    /// <inheritdoc/>
    public int ChangePassword(SessionAttempt attempt, PasswordChange change)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(change);

        ConnectedPlayer player = _sessionVerifier.Verify(attempt.SessionToken, attempt.OccurredAt);
        Account account = FindAccount(player.AccountId);
        if (!account.HasPassword())
        {
            throw new PasswordChangeRejectedException(PasswordChangeRejection.GuestAccount);
        }

        var accessAttempt = new AccessAttempt(player.Nickname, attempt.Connection, attempt.OccurredAt);
        var passwordAttempt = new PasswordAttempt(change.CurrentPassword, accessAttempt, PasswordUse.AccountSettings);
        if (!_passwordVerifier.CheckPassword(account, passwordAttempt))
        {
            throw new PasswordChangeRejectedException(PasswordChangeRejection.WrongPassword);
        }

        RequireNewPassword(account, change, accessAttempt);
        HashedPassword newPassword = _passwordHasher.HashNewPassword(change.NewPassword);
        Func<IReadOnlyList<Session>> applyChange = () => ApplyChange(account, newPassword, attempt);
        IReadOnlyList<Session> closedSessions = _unitOfWork.RunInTransaction(applyChange);
        CloseChannels(closedSessions);
        _logger.Info($"Password changed. AccountId={account.AccountId}; ClosedSessions={closedSessions.Count}");
        _noticeSender.Send(account, VerificationEmailKind.PasswordChangedNotice);
        return closedSessions.Count;
    }

    private Account FindAccount(int accountId)
    {
        Lookup<Account> foundAccount = _unitOfWork.Accounts.FindById(accountId);
        return foundAccount.GetValue();
    }

    private bool IsCurrentPassword(Account account, string password)
    {
        return _passwordHasher.IsPasswordCorrect(password, account.PasswordHash, account.PasswordSalt);
    }

    private void RequireNewPassword(Account account, PasswordChange change, AccessAttempt attempt)
    {
        string email = account.Email ?? string.Empty;
        PasswordShortfalls shortfalls = PasswordPolicy.FindShortfalls(change.NewPassword, account.Nickname, email);
        if (shortfalls != PasswordShortfalls.None)
        {
            throw RejectChange(PasswordChangeRejection.PolicyNotMet, account, attempt);
        }

        if (IsCurrentPassword(account, change.NewPassword))
        {
            throw RejectChange(PasswordChangeRejection.SamePassword, account, attempt);
        }
    }

    private PasswordChangeRejectedException RejectChange(
        PasswordChangeRejection rejection,
        Account account,
        AccessAttempt attempt)
    {
        _logger.Warn($"A password change was turned down. Rejection={rejection}; AccountId={account.AccountId}");
        var accessLog = new AccessLog(AccessLogResult.PasswordChangeRejected, attempt, account.AccountId);
        _unitOfWork.AccessLogs.Add(accessLog);
        _unitOfWork.SaveChanges();
        return new PasswordChangeRejectedException(rejection);
    }

    private IReadOnlyList<Session> ApplyChange(Account account, HashedPassword newPassword, SessionAttempt attempt)
    {
        PasswordLock.Acquire(account, _unitOfWork);
        RequireUnlockedAccount(account, attempt.OccurredAt);
        Session currentSession = FindSession(attempt.SessionToken);
        IReadOnlyList<Session> otherSessions = ListOtherOpenSessions(account, currentSession, attempt.OccurredAt);
        CloseSessions(otherSessions, attempt.OccurredAt);
        account.ChangePassword(newPassword.Hash, newPassword.Salt);
        InvalidatePendingCodes(account.AccountId);
        RecordChange(account, attempt);
        _unitOfWork.SaveChanges();
        return otherSessions;
    }

    private static void RequireUnlockedAccount(Account account, DateTime now)
    {
        if (account.IsLockedAt(now))
        {
            throw new ConcurrentChangeException("The account was locked while its password was being changed.");
        }
    }

    private void RecordChange(Account account, SessionAttempt attempt)
    {
        var accessAttempt = new AccessAttempt(account.Nickname, attempt.Connection, attempt.OccurredAt);
        var accessLog = new AccessLog(AccessLogResult.PasswordChanged, accessAttempt, account.AccountId);
        _unitOfWork.AccessLogs.Add(accessLog);
    }

    private Session FindSession(string sessionToken)
    {
        byte[] tokenHash = _tokenGenerator.Hash(sessionToken);
        Lookup<Session> foundSession = _unitOfWork.Sessions.FindByTokenHash(tokenHash);
        return foundSession.GetValue();
    }

    private IReadOnlyList<Session> ListOtherOpenSessions(Account account, Session currentSession, DateTime now)
    {
        IReadOnlyList<Session> activeSessions = ListActiveSessions(account.AccountId, now);
        IEnumerable<Session> otherSessions = activeSessions
            .Where(session => !session.TokenHash.SequenceEqual(currentSession.TokenHash));
        IReadOnlyList<Session> foundSessions = [.. otherSessions];
        return foundSessions;
    }

    private IReadOnlyList<Session> ListActiveSessions(int accountId, DateTime now)
    {
        IReadOnlyList<Session> openSessions = _unitOfWork.Sessions.ListOpen(accountId);
        IEnumerable<Session> activeSessions = openSessions
            .Where(session => session.IsActiveAt(now));
        IReadOnlyList<Session> foundSessions = [.. activeSessions];
        return foundSessions;
    }

    private static void CloseSessions(IReadOnlyList<Session> sessions, DateTime now)
    {
        foreach (Session session in sessions)
        {
            session.Close(SessionCloseReason.CredentialsChanged, now);
        }
    }

    private void CloseChannels(IReadOnlyList<Session> closedSessions)
    {
        IEnumerable<int> closedSessionIds = closedSessions.Select(session => session.SessionId);
        _sessionChannelCloser.CloseSessionChannels([.. closedSessionIds]);
    }

    private void InvalidatePendingCodes(int accountId)
    {
        VerificationPurpose[] purposes = Enum.GetValues<VerificationPurpose>();
        foreach (VerificationPurpose purpose in purposes)
        {
            IReadOnlyList<VerificationCode> pendingCodes =
                _unitOfWork.VerificationCodes.ListPending(accountId, purpose);
            InvalidateCodes(pendingCodes);
        }
    }

    private static void InvalidateCodes(IReadOnlyList<VerificationCode> codes)
    {
        foreach (VerificationCode code in codes)
        {
            code.Invalidate();
        }
    }
}
