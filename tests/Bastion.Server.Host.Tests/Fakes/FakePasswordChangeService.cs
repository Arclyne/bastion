using System;
using Bastion.Server.Application.Accounts;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakePasswordChangeService : IPasswordChangeService
{
    public int ClosedSessionCountAnswer { get; set; }

    public Exception? Failure { get; set; }

    public SessionAttempt ReceivedAttempt { get; private set; } = FakeConnections.NoSessionAttempt;

    public PasswordChange ReceivedChange { get; private set; } = new(string.Empty, string.Empty);

    public int ChangePassword(SessionAttempt attempt, PasswordChange change)
    {
        ReceivedAttempt = attempt;
        ReceivedChange = change;
        FakeFailure.ThrowIfSet(Failure);
        return ClosedSessionCountAnswer;
    }
}
