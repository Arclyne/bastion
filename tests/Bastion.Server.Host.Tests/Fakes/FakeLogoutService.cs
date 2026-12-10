using System;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeLogoutService : ILogoutService
{
    public Exception? Failure { get; set; }

    public SessionAttempt ReceivedAttempt { get; private set; } = FakeConnections.NoSessionAttempt;

    public void LogOut(SessionAttempt attempt)
    {
        ReceivedAttempt = attempt;
        FakeFailure.ThrowIfSet(Failure);
    }
}
