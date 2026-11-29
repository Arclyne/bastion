using System;
using System.Collections.Generic;

namespace Bastion.Server.Application.Ranking;

public sealed record RankingFilter
{
    private RankingFilter(byte gameModeId, IReadOnlyCollection<int> friendAndOwnAccountIds, bool isFriendsOnly)
    {
        GameModeId = gameModeId;
        FriendAndOwnAccountIds = friendAndOwnAccountIds;
        IsFriendsOnly = isFriendsOnly;
    }

    public byte GameModeId { get; }

    public IReadOnlyCollection<int> FriendAndOwnAccountIds { get; }

    public bool IsFriendsOnly { get; }

    public static RankingFilter CreateGlobal(byte gameModeId)
    {
        int[] noAccountIds = [];
        return new RankingFilter(gameModeId, noAccountIds, isFriendsOnly: false);
    }

    public static RankingFilter CreateForFriends(byte gameModeId, IReadOnlyCollection<int> friendAndOwnAccountIds)
    {
        ArgumentNullException.ThrowIfNull(friendAndOwnAccountIds);

        return new RankingFilter(gameModeId, friendAndOwnAccountIds, isFriendsOnly: true);
    }
}
