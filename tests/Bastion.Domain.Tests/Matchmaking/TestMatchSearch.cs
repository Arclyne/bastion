using System;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matchmaking;
using Bastion.Domain.Statistics;
using Xunit;

namespace Bastion.Domain.Tests.Matchmaking;

public sealed class TestMatchSearch
{
    private const int AccountId = 7;
    private const string Nickname = "marta_muros";

    private static readonly DateTime _startedAt = new(2026, 12, 31, 18, 0, 0, DateTimeKind.Utc);
    private static readonly SearchChoice _choice = new(GameModeCode.Classic, MatchmakingPolicy.DefaultClockMinutes);

    private readonly MatchSearch _matchSearch =
        new(AccountId, Nickname, ModeStatistic.DefaultEloRating, _choice, _startedAt);

    [Fact]
    public void Pair_SearchingPlayer_IsPaired()
    {
        _matchSearch.Pair();

        Assert.True(_matchSearch.IsPaired());
    }

    [Fact]
    public void Pair_AlreadyPaired_ThrowsInvalidOperationException()
    {
        _matchSearch.Pair();

        Assert.Throws<InvalidOperationException>(_matchSearch.Pair);
    }

    [Fact]
    public void ReturnToQueue_PairedPlayer_IsSearchingAgain()
    {
        _matchSearch.Pair();

        _matchSearch.ReturnToQueue();

        Assert.True(_matchSearch.IsSearching());
    }

    [Fact]
    public void ReturnToQueue_PairedPlayer_KeepsTheStart()
    {
        _matchSearch.Pair();

        _matchSearch.ReturnToQueue();

        Assert.Equal(_startedAt, _matchSearch.StartedAt);
    }
}
