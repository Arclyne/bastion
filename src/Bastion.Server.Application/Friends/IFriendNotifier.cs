using System.Collections.Generic;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Friends.Presence;
using Bastion.Server.Application.Friends.Requests;

namespace Bastion.Server.Application.Friends;

public interface IFriendNotifier
{
    void NotifyPresenceChanged(IReadOnlyList<int> recipientAccountIds, FriendPresenceChange change);

    void NotifyFriendRequestReceived(int recipientAccountId, FriendRequestSummary request);

    void NotifyFriendshipStarted(int recipientAccountId, PlayerIdentity friend);
}
