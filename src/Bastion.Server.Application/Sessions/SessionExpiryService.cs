using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Accounts;
using Bastion.Domain.Auditing;
using Bastion.Domain.Common;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Common;
using log4net;

namespace Bastion.Server.Application.Sessions;

/// <inheritdoc/>
public sealed class SessionExpiryService : ISessionExpiryService
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(SessionExpiryService));

    private readonly IUnitOfWork _unitOfWork;
    private readonly ISessionChannelCloser _sessionChannelCloser;

    public SessionExpiryService(IUnitOfWork unitOfWork, ISessionChannelCloser sessionChannelCloser)
    {
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(sessionChannelCloser);

        _unitOfWork = unitOfWork;
        _sessionChannelCloser = sessionChannelCloser;
    }

    /// <inheritdoc/>
    public void CloseExpiredSessions(DateTime now)
    {
        IReadOnlyList<Session> expiredSessions = _unitOfWork.Sessions.ListExpired(now);
        if (expiredSessions.Count == 0)
        {
            return;
        }

        IEnumerable<IGrouping<int, Session>> sessionsByAccount = expiredSessions.GroupBy(session => session.AccountId);
        foreach (IGrouping<int, Session> accountSessions in sessionsByAccount)
        {
            ExpireSessions(accountSessions, now);
        }

        _unitOfWork.SaveChanges();
        IEnumerable<int> expiredSessionIds = expiredSessions.Select(session => session.SessionId);
        _sessionChannelCloser.CloseSessionChannels([.. expiredSessionIds]);
        _logger.Info($"The expired sessions were closed. SessionCount={expiredSessions.Count}");
    }

    private void ExpireSessions(IGrouping<int, Session> accountSessions, DateTime now)
    {
        Lookup<Account> foundAccount = _unitOfWork.Accounts.FindById(accountSessions.Key);
        Account account = foundAccount.GetValue();
        foreach (Session session in accountSessions)
        {
            session.Expire(now);
            RecordExpiry(session, account.Nickname);
        }
    }

    private void RecordExpiry(Session session, string nickname)
    {
        var connection = new ClientConnection(session.IpAddress, session.DeviceFingerprint, session.ClientVersion);
        var attempt = new AccessAttempt(nickname, connection, session.ExpiresAt);
        var accessLog = new AccessLog(AccessLogResult.SessionExpired, attempt, session.AccountId);
        _unitOfWork.AccessLogs.Add(accessLog);
    }
}
