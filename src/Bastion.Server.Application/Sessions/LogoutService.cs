using System;
using Bastion.Domain.Accounts;
using Bastion.Domain.Auditing;
using Bastion.Domain.Common;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Security;
using log4net;

namespace Bastion.Server.Application.Sessions;

/// <inheritdoc/>
public sealed class LogoutService : ILogoutService
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(LogoutService));

    private readonly IUnitOfWork _unitOfWork;
    private readonly ISessionTokenGenerator _tokenGenerator;
    private readonly ISessionChannelCloser _sessionChannelCloser;

    public LogoutService(
        IUnitOfWork unitOfWork,
        ISessionTokenGenerator tokenGenerator,
        ISessionChannelCloser sessionChannelCloser)
    {
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(tokenGenerator);
        ArgumentNullException.ThrowIfNull(sessionChannelCloser);

        _unitOfWork = unitOfWork;
        _tokenGenerator = tokenGenerator;
        _sessionChannelCloser = sessionChannelCloser;
    }

    /// <inheritdoc/>
    public void LogOut(SessionAttempt attempt)
    {
        ArgumentNullException.ThrowIfNull(attempt);

        byte[] tokenHash = _tokenGenerator.Hash(attempt.SessionToken);
        Lookup<Session> foundSession = _unitOfWork.Sessions.FindByTokenHash(tokenHash);
        if (!foundSession.IsFound || !foundSession.GetValue().IsActiveAt(attempt.OccurredAt))
        {
            throw new InvalidSessionException();
        }

        Session session = foundSession.GetValue();
        Account account = FindAccount(session.AccountId);
        session.Close(SessionCloseReason.VoluntaryLogout, attempt.OccurredAt);
        var accessAttempt = new AccessAttempt(account.Nickname, attempt.Connection, attempt.OccurredAt);
        var accessLog = new AccessLog(AccessLogResult.VoluntaryLogout, accessAttempt, account.AccountId);
        _unitOfWork.AccessLogs.Add(accessLog);
        _unitOfWork.SaveChanges();
        _sessionChannelCloser.CloseSessionChannels([session.SessionId]);
        _logger.Info($"The player logged out. AccountId={account.AccountId}; SessionId={session.SessionId}");
    }

    private Account FindAccount(int accountId)
    {
        Lookup<Account> foundAccount = _unitOfWork.Accounts.FindById(accountId);
        return foundAccount.GetValue();
    }
}
