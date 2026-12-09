using System;
using Bastion.Server.Application.Friends;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeFriendPresenceService : IFriendPresenceService
{
    private const int NoAccountId = 0;

    public Exception? Failure { get; set; }

    public int ReceivedConnectedAccountId { get; private set; } = NoAccountId;

    public int ReceivedDisconnectedAccountId { get; private set; } = NoAccountId;

    public DateTime ReceivedNow { get; private set; }

    public void ReportConnected(int accountId)
    {
        ReceivedConnectedAccountId = accountId;
        FakeFailure.ThrowIfSet(Failure);
    }

    public void ReportDisconnected(int accountId, DateTime now)
    {
        ReceivedDisconnectedAccountId = accountId;
        ReceivedNow = now;
        FakeFailure.ThrowIfSet(Failure);
    }
}
