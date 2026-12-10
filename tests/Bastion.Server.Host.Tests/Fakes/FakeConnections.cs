using System;
using Bastion.Domain.Auditing;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;

namespace Bastion.Server.Host.Tests.Fakes;

public static class FakeConnections
{
    public static readonly ClientConnection NoConnection = new(string.Empty, string.Empty, string.Empty);

    public static readonly AccessAttempt NoAccessAttempt = new(string.Empty, NoConnection, DateTime.MinValue);

    public static readonly SessionAttempt NoSessionAttempt = new(string.Empty, NoConnection, DateTime.MinValue);
}
