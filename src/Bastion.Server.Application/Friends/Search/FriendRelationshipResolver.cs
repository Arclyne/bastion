using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Friends;
using Bastion.Server.Application.Common;

namespace Bastion.Server.Application.Friends.Search;

public sealed class FriendRelationshipResolver
{
    private readonly int _ownAccountId;
    private readonly IReadOnlyList<int> _friendAccountIds;
    private readonly IReadOnlyList<FriendRequest> _pendingRequests;

    private FriendRelationshipResolver(
        int ownAccountId,
        IReadOnlyList<int> friendAccountIds,
        IReadOnlyList<FriendRequest> pendingRequests)
    {
        ArgumentNullException.ThrowIfNull(friendAccountIds);
        ArgumentNullException.ThrowIfNull(pendingRequests);

        _ownAccountId = ownAccountId;
        _friendAccountIds = friendAccountIds;
        _pendingRequests = pendingRequests;
    }

    public static FriendRelationshipResolver Load(IUnitOfWork unitOfWork, int accountId, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(unitOfWork);

        IReadOnlyList<int> friendAccountIds = unitOfWork.Friendships.ListFriendAccountIds(accountId);
        IReadOnlyList<FriendRequest> involvedRequests = unitOfWork.FriendRequests.ListInvolving(accountId);
        IEnumerable<FriendRequest> unexpiredRequests = involvedRequests.Where(request => !request.IsExpiredAt(now));
        List<FriendRequest> pendingRequests = [.. unexpiredRequests];
        return new FriendRelationshipResolver(accountId, friendAccountIds, pendingRequests);
    }

    public FriendRelationship Resolve(int otherAccountId)
    {
        if (otherAccountId == _ownAccountId)
        {
            return FriendRelationship.OwnAccount;
        }

        if (_friendAccountIds.Contains(otherAccountId))
        {
            return FriendRelationship.AlreadyFriends;
        }

        FriendRequest? request = _pendingRequests.FirstOrDefault(pending => IsInvolved(pending, otherAccountId));
        if (request is null)
        {
            return FriendRelationship.None;
        }

        if (request.IsSentBy(_ownAccountId))
        {
            return FriendRelationship.RequestSent;
        }

        return FriendRelationship.RequestReceived;
    }

    private static bool IsInvolved(FriendRequest request, int accountId)
    {
        return request.RequesterId == accountId || request.RecipientId == accountId;
    }
}
