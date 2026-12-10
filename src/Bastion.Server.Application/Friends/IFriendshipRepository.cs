using System.Collections.Generic;
using Bastion.Domain.Friends;
using Bastion.Server.Application.Friends.Roster;

namespace Bastion.Server.Application.Friends;

public interface IFriendshipRepository
{
    IReadOnlyList<FriendSummary> ListFriends(int accountId);

    IReadOnlyList<int> ListFriendAccountIds(int accountId);

    void Add(Friendship friendship);

    bool Remove(int firstAccountId, int secondAccountId);
}
