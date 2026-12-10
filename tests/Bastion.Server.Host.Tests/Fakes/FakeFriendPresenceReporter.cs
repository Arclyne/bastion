using Bastion.Server.Host.Friends;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeFriendPresenceReporter : IFriendPresenceReporter
{
    private const int NoAccountId = 0;

    public int ReceivedConnectedAccountId { get; private set; } = NoAccountId;

    public int ReceivedDisconnectedAccountId { get; private set; } = NoAccountId;

    public int DisconnectCallCount { get; private set; }

    public void ReportConnected(int accountId)
    {
        ReceivedConnectedAccountId = accountId;
    }

    public void ReportDisconnected(int accountId)
    {
        DisconnectCallCount++;
        ReceivedDisconnectedAccountId = accountId;
    }
}
