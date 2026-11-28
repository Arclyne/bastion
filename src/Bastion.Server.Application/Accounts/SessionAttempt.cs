using System;
using Bastion.Domain.Sessions;

namespace Bastion.Server.Application.Accounts;

public sealed record SessionAttempt
{
    public SessionAttempt(string sessionToken, ClientConnection connection, DateTime occurredAt)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(connection);

        SessionToken = sessionToken;
        Connection = connection;
        OccurredAt = occurredAt;
    }

    public string SessionToken { get; }

    public ClientConnection Connection { get; }

    public DateTime OccurredAt { get; }
}
