using System.Collections.Generic;
using Bastion.Domain.Common;
using Bastion.Domain.Friends;
using Bastion.Server.Application.Friends.Requests;

namespace Bastion.Server.Application.Friends;

public interface IFriendRequestRepository
{
    Lookup<FriendRequest> FindBetween(int firstAccountId, int secondAccountId);

    IReadOnlyList<FriendRequest> ListInvolving(int accountId);

    IReadOnlyList<FriendRequestSummary> ListReceived(int accountId);

    IReadOnlyList<FriendRequestSummary> ListSent(int accountId);

    void Add(FriendRequest request);

    void Remove(FriendRequest request);
}
