using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Accounts;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Common;

namespace Bastion.Server.Application.Sessions;

public static class ActiveSessions
{
    public static void CloseAll(Account account, DateTime now, IUnitOfWork unitOfWork)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        IReadOnlyList<Session> openSessions = unitOfWork.Sessions.ListOpen(account.AccountId);
        IEnumerable<Session> activeSessions = openSessions
            .Where(session => session.IsActiveAt(now));
        foreach (Session session in activeSessions)
        {
            session.Close(SessionCloseReason.CredentialsChanged, now);
        }
    }
}
