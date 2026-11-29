using Bastion.Server.Application.Ranking;
using Xunit;

namespace Bastion.Server.Application.Tests.Ranking;

public sealed class TestRankingFilter
{
    private const byte ClassicGameModeId = 1;
    private const int AccountId = 3;
    private const int FriendAccountId = 4;

    private static readonly int[] _friendAndOwnAccountIds = [FriendAccountId, AccountId];

    [Fact]
    public void CreateGlobal_GameMode_IsNotFriendsOnly()
    {
        var filter = RankingFilter.CreateGlobal(ClassicGameModeId);

        Assert.False(filter.IsFriendsOnly);
    }

    [Fact]
    public void CreateForFriends_FriendAndOwnAccountIds_IsFriendsOnly()
    {
        var filter = RankingFilter.CreateForFriends(ClassicGameModeId, _friendAndOwnAccountIds);

        Assert.True(filter.IsFriendsOnly);
    }
}
