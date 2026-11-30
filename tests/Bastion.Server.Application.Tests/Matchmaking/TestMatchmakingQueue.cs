using System;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matchmaking;
using Bastion.Server.Application.Matchmaking;
using Xunit;

namespace Bastion.Server.Application.Tests.Matchmaking;

public sealed class TestMatchmakingQueue
{
    private const int FirstAccountId = 1;
    private const int SecondAccountId = 2;
    private const string FirstNickname = "marta_muros";
    private const string SecondNickname = "leo_peon";
    private const int ThirdAccountId = 3;
    private const int FourthAccountId = 4;
    private const string ThirdNickname = "ana_alfil";
    private const string FourthNickname = "rui_torre";
    private const byte TenMinutes = 10;
    private const int FourPlayers = 4;

    private static readonly DateTime _startedAt = new DateTime(2026, 11, 2, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _presenceCheckAt = _startedAt.Add(MatchmakingPolicy.PresenceCheckInterval);
    private static readonly DateTime _responseDeadline = _presenceCheckAt.Add(MatchmakingPolicy.PresenceResponseWindow);
    private static readonly SearchChoice _classicChoice =
        new SearchChoice(GameModeCode.Classic, MatchmakingPolicy.DefaultClockMinutes);
    private static readonly SearchChoice _classicLongChoice = new SearchChoice(GameModeCode.Classic, TenMinutes);
    private static readonly SearchChoice _quickChoice =
        new SearchChoice(GameModeCode.Quick, MatchmakingPolicy.DefaultClockMinutes);
    private static readonly SearchChoice _fourPlayersChoice =
        new SearchChoice(GameModeCode.FourPlayers, MatchmakingPolicy.DefaultClockMinutes);

    private readonly MatchmakingQueue _matchmakingQueue = new MatchmakingQueue();

    public TestMatchmakingQueue()
    {
        AddFirstSearch();
    }

    [Fact]
    public void TryAdd_PlayerAlreadySearching_ReturnsFalse()
    {
        var repeatedSearch = new MatchSearch(FirstAccountId, FirstNickname, _classicChoice, _startedAt);

        bool isAdded = _matchmakingQueue.TryAdd(repeatedSearch);

        Assert.False(isAdded);
    }

    [Fact]
    public void Review_TwoWaitingPlayers_PairsThem()
    {
        AddSecondSearch(_startedAt);

        QueueReview review = _matchmakingQueue.Review(_startedAt);

        Assert.Single(review.Pairings);
    }

    [Fact]
    public void Review_SameModeAnotherClock_DoesNotPairThem()
    {
        AddSearch(SecondAccountId, SecondNickname, _classicLongChoice);

        QueueReview review = _matchmakingQueue.Review(_startedAt);

        Assert.Empty(review.Pairings);
    }

    [Fact]
    public void Review_SameClockAnotherMode_DoesNotPairThem()
    {
        AddSearch(SecondAccountId, SecondNickname, _quickChoice);

        QueueReview review = _matchmakingQueue.Review(_startedAt);

        Assert.Empty(review.Pairings);
    }

    [Fact]
    public void Review_TwoPlayersInFourPlayerMode_WaitsForFour()
    {
        _matchmakingQueue.TryRemove(FirstAccountId);
        AddSearch(FirstAccountId, FirstNickname, _fourPlayersChoice);
        AddSearch(SecondAccountId, SecondNickname, _fourPlayersChoice);

        QueueReview review = _matchmakingQueue.Review(_startedAt);

        Assert.Empty(review.Pairings);
    }

    [Fact]
    public void Review_FourPlayersInFourPlayerMode_PairsAllFour()
    {
        _matchmakingQueue.TryRemove(FirstAccountId);
        AddSearch(FirstAccountId, FirstNickname, _fourPlayersChoice);
        AddSearch(SecondAccountId, SecondNickname, _fourPlayersChoice);
        AddSearch(ThirdAccountId, ThirdNickname, _fourPlayersChoice);
        AddSearch(FourthAccountId, FourthNickname, _fourPlayersChoice);

        QueueReview review = _matchmakingQueue.Review(_startedAt);

        MatchPairing pairing = Assert.Single(review.Pairings);
        (SearchChoice Choice, int PlayerCount) paired = (pairing.Choice, pairing.Players.Count);
        Assert.Equal((_fourPlayersChoice, FourPlayers), paired);
    }

    [Fact]
    public void Review_FifteenMinutesWaiting_RequestsPresence()
    {
        QueueReview review = _matchmakingQueue.Review(_presenceCheckAt);

        Assert.Single(review.PresenceRequests);
    }

    [Fact]
    public void Review_PlayerAwaitingPresence_IsNotPaired()
    {
        _matchmakingQueue.Review(_presenceCheckAt);
        AddSecondSearch(_presenceCheckAt);

        QueueReview review = _matchmakingQueue.Review(_presenceCheckAt);

        Assert.Empty(review.Pairings);
    }

    [Fact]
    public void Review_PresenceUnanswered_EndsSearch()
    {
        _matchmakingQueue.Review(_presenceCheckAt);

        QueueReview review = _matchmakingQueue.Review(_responseDeadline);

        Assert.Single(review.ExpiredSearches);
    }

    [Fact]
    public void Review_PresenceConfirmed_KeepsSearching()
    {
        _matchmakingQueue.Review(_presenceCheckAt);
        _matchmakingQueue.ConfirmPresence(FirstAccountId, _presenceCheckAt);

        QueueReview review = _matchmakingQueue.Review(_responseDeadline);

        Assert.Empty(review.ExpiredSearches);
    }

    private void AddFirstSearch()
    {
        var firstSearch = new MatchSearch(FirstAccountId, FirstNickname, _classicChoice, _startedAt);
        _matchmakingQueue.TryAdd(firstSearch);
    }

    private void AddSearch(int accountId, string nickname, SearchChoice choice)
    {
        var matchSearch = new MatchSearch(accountId, nickname, choice, _startedAt);
        _matchmakingQueue.TryAdd(matchSearch);
    }

    private void AddSecondSearch(DateTime startedAt)
    {
        var secondSearch = new MatchSearch(SecondAccountId, SecondNickname, _classicChoice, startedAt);
        _matchmakingQueue.TryAdd(secondSearch);
    }
}
