using System;
using Bastion.Domain.Auditing;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Security;

namespace Bastion.Server.Application.Sessions;

public static class SessionFactory
{
    public static Session Create(int accountId, GeneratedToken token, AccessAttempt attempt)
    {
        ArgumentNullException.ThrowIfNull(token);
        ArgumentNullException.ThrowIfNull(attempt);

        var session = new Session(accountId, token.TokenHash, attempt.OccurredAt, attempt.Connection);
        return session;
    }
}
