namespace Bastion.Server.Host.Friends;

public interface IFriendPresenceReporter
{
    void ReportDisconnected(int accountId);
}
