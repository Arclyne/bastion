using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Accounts;
using Bastion.Domain.Auditing;
using Bastion.Domain.Common;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Security;
using Bastion.Server.Application.Sessions;
using log4net;

namespace Bastion.Server.Application.Accounts;

/// <inheritdoc/>
public sealed class PasswordChangeService : IPasswordChangeService
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(PasswordChangeService));

    private readonly IUnitOfWork _unitOfWork;
    private readonly ISessionVerifier _sessionVerifier;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ISessionTokenGenerator _tokenGenerator;

    public PasswordChangeService(
        IUnitOfWork unitOfWork,
        ISessionVerifier sessionVerifier,
        IPasswordHasher passwordHasher,
        ISessionTokenGenerator tokenGenerator)
    {
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(sessionVerifier);
        ArgumentNullException.ThrowIfNull(passwordHasher);
        ArgumentNullException.ThrowIfNull(tokenGenerator);

        _unitOfWork = unitOfWork;
        _sessionVerifier = sessionVerifier;
        _passwordHasher = passwordHasher;
        _tokenGenerator = tokenGenerator;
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
        RequireCurrentPassword(account, accessAttempt, change.CurrentPassword);
        RequireNewPassword(account, change);
        Session currentSession = FindSession(attempt.SessionToken);
        IReadOnlyList<Session> otherSessions = ListOtherOpenSessions(account, currentSession, attempt.OccurredAt);
        CloseSessions(otherSessions, attempt.OccurredAt);
        Action saveNewPassword = () => SaveNewPassword(account, change.NewPassword);
        _unitOfWork.RunInTransaction(saveNewPassword);
        RecordAccessLog(AccessLogResult.PasswordChanged, accessAttempt, account.AccountId);
        return otherSessions.Count;
    }

    private Account FindAccount(int accountId)
    {
        Lookup<Account> foundAccount = _unitOfWork.Accounts.FindById(accountId);
        return foundAccount.GetValue();
    }

    private void RequireCurrentPassword(Account account, AccessAttempt attempt, string currentPassword)
    {
        if (account.IsLockedAt(attempt.OccurredAt))
        {
            RecordAccessLog(AccessLogResult.AccountLocked, attempt, account.AccountId);
            throw AccountRestrictedException.ForLockedAccount(account, attempt.OccurredAt);
        }

        if (!IsCurrentPassword(account, currentPassword))
        {
            throw RejectCurrentPassword(account, attempt);
        }
    }

    private bool IsCurrentPassword(Account account, string password)
    {
        return _passwordHasher.IsPasswordCorrect(password, account.PasswordHash, account.PasswordSalt);
    }

    private Exception RejectCurrentPassword(Account account, AccessAttempt attempt)
    {
        account.RecordFailedLogin(attempt.OccurredAt);
        bool isAccountLocked = account.IsLockedAt(attempt.OccurredAt);
        if (isAccountLocked)
        {
            IReadOnlyList<Session> activeSessions = ListActiveSessions(account.AccountId, attempt.OccurredAt);
            CloseSessions(activeSessions, attempt.OccurredAt);
        }

        RecordAccessLog(AccessLogResult.WrongPassword, attempt, account.AccountId);
        if (isAccountLocked)
        {
            return AccountRestrictedException.ForLockedAccount(account, attempt.OccurredAt);
        }

        return new PasswordChangeRejectedException(PasswordChangeRejection.WrongPassword);
    }

    private void RequireNewPassword(Account account, PasswordChange change)
    {
        string email = account.Email ?? string.Empty;
        PasswordShortfalls shortfalls = PasswordPolicy.FindShortfalls(change.NewPassword, account.Nickname, email);
        if (shortfalls != PasswordShortfalls.None)
        {
            _logger.Warn($"A new password that breaks the policy reached the server. AccountId={account.AccountId}");
            throw new PasswordChangeRejectedException(PasswordChangeRejection.PolicyNotMet);
        }

        if (IsCurrentPassword(account, change.NewPassword))
        {
            throw new PasswordChangeRejectedException(PasswordChangeRejection.SamePassword);
        }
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

    private void SaveNewPassword(Account account, string newPassword)
    {
        HashedPassword hashedPassword = _passwordHasher.HashNewPassword(newPassword);
        account.ChangePassword(hashedPassword.Hash, hashedPassword.Salt);
        InvalidatePendingCodes(account.AccountId);
        _unitOfWork.SaveChanges();
    }

    private static void CloseSessions(IReadOnlyList<Session> sessions, DateTime now)
    {
        foreach (Session session in sessions)
        {
            session.Close(SessionCloseReason.CredentialsChanged, now);
        }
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

    private void RecordAccessLog(AccessLogResult result, AccessAttempt attempt, int accountId)
    {
        var accessLog = new AccessLog(result, attempt, accountId);
        _unitOfWork.AccessLogs.Add(accessLog);
        _unitOfWork.SaveChanges();
        string message = $"Password change processed. Result={result}; AccountId={accountId}";
        if (result == AccessLogResult.PasswordChanged)
        {
            _logger.Info(message);
            return;
        }

        _logger.Warn(message);
    }
}
