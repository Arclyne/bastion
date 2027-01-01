using System;
using System.Linq;
using Bastion.Domain.Common;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matchmaking;
using Bastion.Domain.Statistics;
using Bastion.Server.Application.Matchmaking;
using Bastion.Server.Application.Matchmaking.Pool;
using Xunit;

namespace Bastion.Server.Application.Tests.Matchmaking;

public sealed class TestMatchmakingPool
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
    private const int DuelPlayers = 2;
    private const short FarEloRating = 1300;
    private const short NearEloRating = 1080;
    private const short StrongEloRating = 1600;
    private const int FifthAccountId = 5;
    private const string FifthNickname = "eva_muro";

    private static readonly DateTime _startedAt = new(2026, 11, 2, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _windowWidenedAt = _startedAt.AddMinutes(2);
    private static readonly DateTime _presenceCheckAt = _startedAt.Add(MatchmakingPolicy.PresenceCheckInterval);
    private static readonly DateTime _responseDeadline = _presenceCheckAt.Add(MatchmakingPolicy.PresenceResponseWindow);

    private static readonly SearchChoice _classicChoice =
        new(GameModeCode.Classic, MatchmakingPolicy.DefaultClockMinutes);

    private static readonly SearchChoice _classicLongChoice = new(GameModeCode.Classic, TenMinutes);

    private static readonly SearchChoice _quickChoice =
        new(GameModeCode.Quick, MatchmakingPolicy.DefaultClockMinutes);

    private static readonly SearchChoice _fourPlayersChoice =
        new(GameModeCode.FourPlayers, MatchmakingPolicy.DefaultClockMinutes);

    private readonly MatchmakingPool _matchmakingPool = new();

    public TestMatchmakingPool()
    {
        AddFirstSearch();
    }

    [Fact]
    public void Place_SameChoiceAgain_KeepsTheWaitingTime()
    {
        PlaceFirstPlayerAgain(_classicChoice, _windowWidenedAt);

        Lookup<DateTime> foundSearchStart = _matchmakingPool.FindSearchStart(FirstAccountId);
        Assert.Equal(_startedAt, foundSearchStart.GetValue());
    }

    [Fact]
    public void Place_SameChoiceWhileAwaitingPresence_CountsAsPresent()
    {
        _matchmakingPool.Review(_presenceCheckAt);

        PlaceFirstPlayerAgain(_classicChoice, _presenceCheckAt);

        Assert.False(_matchmakingPool.IsAwaitingPresence(FirstAccountId));
    }

    [Fact]
    public void Place_OtherChoice_StartsTheWaitAgain()
    {
        PlaceFirstPlayerAgain(_quickChoice, _windowWidenedAt);

        Lookup<DateTime> foundSearchStart = _matchmakingPool.FindSearchStart(FirstAccountId);
        Assert.Equal(_windowWidenedAt, foundSearchStart.GetValue());
    }

    [Fact]
    public void Place_OtherChoice_StopsPairingInTheFirstOne()
    {
        PlaceFirstPlayerAgain(_quickChoice, _startedAt);
        AddSecondSearch(_startedAt);

        PoolReview review = _matchmakingPool.Review(_startedAt);

        Assert.Empty(review.Pairings);
    }

    [Fact]
    public void Review_TwoWaitingPlayers_PairsThem()
    {
        AddSecondSearch(_startedAt);

        PoolReview review = _matchmakingPool.Review(_startedAt);

        Assert.Single(review.Pairings);
    }

    [Fact]
    public void Review_SameModeAnotherClock_DoesNotPairThem()
    {
        AddSearch(SecondAccountId, SecondNickname, _classicLongChoice);

        PoolReview review = _matchmakingPool.Review(_startedAt);

        Assert.Empty(review.Pairings);
    }

    [Fact]
    public void Review_SameClockAnotherMode_DoesNotPairThem()
    {
        AddSearch(SecondAccountId, SecondNickname, _quickChoice);

        PoolReview review = _matchmakingPool.Review(_startedAt);

        Assert.Empty(review.Pairings);
    }

    [Fact]
    public void Review_TwoPlayersInFourPlayerMode_WaitsForFour()
    {
        _matchmakingPool.TryRemove(FirstAccountId);
        AddSearch(FirstAccountId, FirstNickname, _fourPlayersChoice);
        AddSearch(SecondAccountId, SecondNickname, _fourPlayersChoice);

        PoolReview review = _matchmakingPool.Review(_startedAt);

        Assert.Empty(review.Pairings);
    }

    [Fact]
    public void Review_FourPlayersInFourPlayerMode_PairsAllFour()
    {
        _matchmakingPool.TryRemove(FirstAccountId);
        AddSearch(FirstAccountId, FirstNickname, _fourPlayersChoice);
        AddSearch(SecondAccountId, SecondNickname, _fourPlayersChoice);
        AddSearch(ThirdAccountId, ThirdNickname, _fourPlayersChoice);
        AddSearch(FourthAccountId, FourthNickname, _fourPlayersChoice);

        PoolReview review = _matchmakingPool.Review(_startedAt);

        MatchPairing pairing = Assert.Single(review.Pairings);
        (SearchChoice Choice, int PlayerCount) paired = (pairing.Choice, pairing.Players.Count);
        Assert.Equal((_fourPlayersChoice, FourPlayers), paired);
    }

    [Fact]
    public void Review_RivalOutsideEloWindow_DoesNotPairThem()
    {
        AddSearchWithElo(SecondAccountId, SecondNickname, FarEloRating, _startedAt);

        PoolReview review = _matchmakingPool.Review(_startedAt);

        Assert.Empty(review.Pairings);
    }

    [Fact]
    public void Review_EloWindowWidenedByWaiting_PairsThem()
    {
        AddSearchWithElo(SecondAccountId, SecondNickname, FarEloRating, _startedAt);

        PoolReview review = _matchmakingPool.Review(_windowWidenedAt);

        Assert.Single(review.Pairings);
    }

    [Fact]
    public void Review_LongestWaitingWindowCoversNewRival_PairsThem()
    {
        AddSearchWithElo(SecondAccountId, SecondNickname, FarEloRating, _windowWidenedAt);

        PoolReview review = _matchmakingPool.Review(_windowWidenedAt);

        Assert.Single(review.Pairings);
    }

    [Fact]
    public void Review_NearRivalWaitedLess_PairsWithinEloWindow()
    {
        AddSearchWithElo(SecondAccountId, SecondNickname, FarEloRating, _startedAt);
        AddSearchWithElo(ThirdAccountId, ThirdNickname, NearEloRating, _startedAt.AddSeconds(1));

        PoolReview review = _matchmakingPool.Review(_startedAt.AddSeconds(1));

        MatchPairing pairing = Assert.Single(review.Pairings);
        Assert.Contains(pairing.Players, player => player.AccountId == ThirdAccountId);
    }

    [Fact]
    public void Review_LongestWaitingWithTwoAllowedRivals_PairsTheClosest()
    {
        AddSearchWithElo(SecondAccountId, SecondNickname, FarEloRating, _windowWidenedAt);
        AddSearchWithElo(ThirdAccountId, ThirdNickname, NearEloRating, _windowWidenedAt);

        PoolReview review = _matchmakingPool.Review(_windowWidenedAt);

        MatchPairing pairing = Assert.Single(review.Pairings);
        Assert.Contains(pairing.Players, player => player.AccountId == ThirdAccountId);
    }

    [Fact]
    public void Review_LongestWaitingWithoutRival_PairsTheNextTwo()
    {
        AddSearchWithElo(SecondAccountId, SecondNickname, StrongEloRating, _startedAt.AddSeconds(1));
        AddSearchWithElo(ThirdAccountId, ThirdNickname, StrongEloRating, _startedAt.AddSeconds(1));

        PoolReview review = _matchmakingPool.Review(_startedAt.AddSeconds(1));

        MatchPairing pairing = Assert.Single(review.Pairings);
        Assert.DoesNotContain(pairing.Players, player => player.AccountId == FirstAccountId);
    }

    [Fact]
    public void Review_FarRivalJoinedFirstInFourPlayerMode_PairsTheCloseFour()
    {
        _matchmakingPool.TryRemove(FirstAccountId);
        AddFourPlayerSearch(FirstAccountId, FirstNickname, ModeStatistic.DefaultEloRating, _startedAt);
        AddFourPlayerSearch(SecondAccountId, SecondNickname, FarEloRating, _windowWidenedAt);
        AddFourPlayerSearch(ThirdAccountId, ThirdNickname, ModeStatistic.DefaultEloRating, _windowWidenedAt);
        AddFourPlayerSearch(FourthAccountId, FourthNickname, ModeStatistic.DefaultEloRating, _windowWidenedAt);
        AddFourPlayerSearch(FifthAccountId, FifthNickname, ModeStatistic.DefaultEloRating, _windowWidenedAt);

        PoolReview review = _matchmakingPool.Review(_windowWidenedAt);

        MatchPairing pairing = Assert.Single(review.Pairings);
        Assert.DoesNotContain(pairing.Players, player => player.AccountId == SecondAccountId);
    }

    [Fact]
    public void Review_FourthPlayerOutsideEloWindow_WaitsForFour()
    {
        _matchmakingPool.TryRemove(FirstAccountId);
        AddSearch(FirstAccountId, FirstNickname, _fourPlayersChoice);
        AddSearch(SecondAccountId, SecondNickname, _fourPlayersChoice);
        AddSearch(ThirdAccountId, ThirdNickname, _fourPlayersChoice);
        var farSearch = new MatchSearch(FourthAccountId, FourthNickname, FarEloRating, _fourPlayersChoice, _startedAt);
        _matchmakingPool.Place(farSearch);

        PoolReview review = _matchmakingPool.Review(_startedAt);

        Assert.Empty(review.Pairings);
    }

    [Fact]
    public void Review_FifteenMinutesWaiting_RequestsPresence()
    {
        PoolReview review = _matchmakingPool.Review(_presenceCheckAt);

        Assert.Single(review.PresenceRequests);
    }

    [Fact]
    public void Review_PlayerAwaitingPresence_IsNotPaired()
    {
        _matchmakingPool.Review(_presenceCheckAt);
        AddSecondSearch(_presenceCheckAt);

        PoolReview review = _matchmakingPool.Review(_presenceCheckAt);

        Assert.Empty(review.Pairings);
    }

    [Fact]
    public void Review_PresenceUnanswered_EndsSearch()
    {
        _matchmakingPool.Review(_presenceCheckAt);

        PoolReview review = _matchmakingPool.Review(_responseDeadline);

        Assert.Single(review.ExpiredSearches);
    }

    [Fact]
    public void Review_PresenceConfirmed_KeepsSearching()
    {
        _matchmakingPool.Review(_presenceCheckAt);
        _matchmakingPool.ConfirmPresence(FirstAccountId, _presenceCheckAt);

        PoolReview review = _matchmakingPool.Review(_responseDeadline);

        Assert.Empty(review.ExpiredSearches);
    }

    [Fact]
    public void Review_PairingInProgress_DoesNotPairThemAgain()
    {
        PairBothPlayers();

        PoolReview review = _matchmakingPool.Review(_startedAt);

        Assert.Empty(review.Pairings);
    }

    [Fact]
    public void Review_PairingInProgress_AsksForNoPresence()
    {
        PairBothPlayers();

        PoolReview review = _matchmakingPool.Review(_presenceCheckAt);

        Assert.Empty(review.PresenceRequests);
    }

    [Fact]
    public void IsSearching_PairedPlayer_ReturnsTrue()
    {
        PairBothPlayers();

        Assert.True(_matchmakingPool.IsSearching(FirstAccountId));
    }

    [Fact]
    public void IsAwaitingPresence_PairedPlayer_ReturnsFalse()
    {
        PairBothPlayers();

        Assert.False(_matchmakingPool.IsAwaitingPresence(FirstAccountId));
    }

    [Fact]
    public void IsStillPaired_NobodyLeft_ReturnsTrue()
    {
        MatchPairing pairing = PairBothPlayers();

        Assert.True(_matchmakingPool.IsStillPaired(pairing));
    }

    [Fact]
    public void IsStillPaired_PlayerLeft_ReturnsFalse()
    {
        MatchPairing pairing = PairBothPlayers();
        _matchmakingPool.TryRemove(SecondAccountId);

        Assert.False(_matchmakingPool.IsStillPaired(pairing));
    }

    [Fact]
    public void IsStillPaired_PlayerLeftAndCameBack_ReturnsFalse()
    {
        MatchPairing pairing = PairBothPlayers();
        _matchmakingPool.TryRemove(SecondAccountId);
        AddSecondSearch(_startedAt);

        Assert.False(_matchmakingPool.IsStillPaired(pairing));
    }

    [Fact]
    public void IsStillPaired_PlayerChoseAnotherMode_ReturnsFalse()
    {
        MatchPairing pairing = PairBothPlayers();
        PlaceFirstPlayerAgain(_quickChoice, _startedAt);

        Assert.False(_matchmakingPool.IsStillPaired(pairing));
    }

    [Fact]
    public void Complete_Pairing_TakesItsPlayersOut()
    {
        MatchPairing pairing = PairBothPlayers();

        _matchmakingPool.Complete(pairing);

        Assert.False(_matchmakingPool.IsSearching(FirstAccountId));
    }

    [Fact]
    public void Release_Pairing_LetsThemBePairedAgain()
    {
        MatchPairing pairing = PairBothPlayers();

        _matchmakingPool.Release(pairing);

        PoolReview review = _matchmakingPool.Review(_startedAt);
        Assert.Single(review.Pairings);
    }

    [Fact]
    public void UndoPairing_Pairing_LetsThemBePairedAgain()
    {
        MatchPairing pairing = PairBothPlayers();

        _matchmakingPool.UndoPairing(pairing);

        PoolReview review = _matchmakingPool.Review(_startedAt);
        Assert.Single(review.Pairings);
    }

    [Fact]
    public void UndoPairing_PlayerAwaitingPresence_KeepsWaitingForTheAnswer()
    {
        MatchPairing pairing = PairBothPlayers();
        _matchmakingPool.Release(pairing);
        _matchmakingPool.TryRemove(SecondAccountId);
        _matchmakingPool.Review(_presenceCheckAt);

        _matchmakingPool.UndoPairing(pairing);

        Assert.True(_matchmakingPool.IsAwaitingPresence(FirstAccountId));
    }

    [Fact]
    public void Release_PlayerAwaitingPresence_KeepsWaitingForTheAnswer()
    {
        MatchPairing pairing = PairBothPlayers();
        _matchmakingPool.Release(pairing);
        _matchmakingPool.TryRemove(SecondAccountId);
        _matchmakingPool.Review(_presenceCheckAt);

        _matchmakingPool.Release(pairing);

        Assert.True(_matchmakingPool.IsAwaitingPresence(FirstAccountId));
    }

    [Fact]
    public void Review_LastAllowedPairing_StillPairsThem()
    {
        AddSecondSearch(_startedAt);
        PairAndRelease(MatchmakingPolicy.MaximumPairingCount - 1);

        PoolReview review = _matchmakingPool.Review(_startedAt);

        Assert.Single(review.Pairings);
    }

    [Fact]
    public void Review_PresenceJustConfirmed_DoesNotAskAgain()
    {
        _matchmakingPool.Review(_presenceCheckAt);
        _matchmakingPool.ConfirmPresence(FirstAccountId, _responseDeadline);

        PoolReview review = _matchmakingPool.Review(_responseDeadline);

        Assert.Empty(review.PresenceRequests);
    }

    [Fact]
    public void Review_PresenceUnanswered_LeavesNobodyInThePool()
    {
        _matchmakingPool.Review(_presenceCheckAt);

        _matchmakingPool.Review(_responseDeadline);

        Assert.False(_matchmakingPool.IsSearching(FirstAccountId));
    }

    [Fact]
    public void Review_ThreeWaitingPlayers_PairsNobodyTwice()
    {
        AddSecondSearch(_startedAt);
        AddSearch(ThirdAccountId, ThirdNickname, _classicChoice);

        PoolReview review = _matchmakingPool.Review(_startedAt);

        Assert.Single(review.Pairings);
    }

    [Fact]
    public void Review_ClockSetBack_KeepsTheInitialWindow()
    {
        short closeEloRating = (short)(ModeStatistic.DefaultEloRating + MatchmakingPolicy.InitialEloWindow);
        AddSearchWithElo(SecondAccountId, SecondNickname, closeEloRating, _startedAt);
        DateTime clockSetBackAt = _startedAt - MatchmakingPolicy.PresenceCheckInterval;

        PoolReview review = _matchmakingPool.Review(clockSetBackAt);

        Assert.Single(review.Pairings);
    }

    [Fact]
    public void Review_TwoRivalsTooFarFromEachOther_PairsNobody()
    {
        short higherEloRating = (short)(ModeStatistic.DefaultEloRating + MatchmakingPolicy.InitialEloWindow);
        short lowerEloRating = (short)(ModeStatistic.DefaultEloRating - MatchmakingPolicy.InitialEloWindow);
        AddFourPlayerSearch(SecondAccountId, SecondNickname, ModeStatistic.DefaultEloRating, _startedAt);
        AddFourPlayerSearch(ThirdAccountId, ThirdNickname, ModeStatistic.DefaultEloRating, _startedAt);
        AddFourPlayerSearch(FourthAccountId, FourthNickname, higherEloRating, _startedAt);
        AddFourPlayerSearch(FifthAccountId, FifthNickname, lowerEloRating, _startedAt);

        PoolReview review = _matchmakingPool.Review(_startedAt);

        Assert.Empty(review.Pairings);
    }

    [Fact]
    public void Review_LastPairingInProgress_KeepsBothInThePool()
    {
        AddSecondSearch(_startedAt);
        PairAndRelease(MatchmakingPolicy.MaximumPairingCount - 1);
        _matchmakingPool.Review(_startedAt);

        PoolReview review = _matchmakingPool.Review(_startedAt);

        Assert.Empty(review.UnpairableSearches);
    }

    [Fact]
    public void Review_PairingsUsedUp_EndsBothSearches()
    {
        AddSecondSearch(_startedAt);
        PairAndRelease(MatchmakingPolicy.MaximumPairingCount);

        PoolReview review = _matchmakingPool.Review(_startedAt);

        Assert.Equal(DuelPlayers, review.UnpairableSearches.Count);
    }

    [Fact]
    public void Review_PairingsUsedUp_LeavesNobodyInThePool()
    {
        AddSecondSearch(_startedAt);
        PairAndRelease(MatchmakingPolicy.MaximumPairingCount);

        _matchmakingPool.Review(_startedAt);

        Assert.False(_matchmakingPool.IsSearching(FirstAccountId));
    }

    private MatchPairing PairBothPlayers()
    {
        AddSecondSearch(_startedAt);
        PoolReview review = _matchmakingPool.Review(_startedAt);
        return review.Pairings.Single();
    }

    private void PairAndRelease(int pairingCount)
    {
        for (int pairedTimes = 0; pairedTimes < pairingCount; pairedTimes++)
        {
            PoolReview review = _matchmakingPool.Review(_startedAt);
            _matchmakingPool.Release(review.Pairings.Single());
        }
    }

    private void PlaceFirstPlayerAgain(SearchChoice choice, DateTime startedAt)
    {
        var repeatedSearch = new MatchSearch(
            FirstAccountId,
            FirstNickname,
            ModeStatistic.DefaultEloRating,
            choice,
            startedAt);
        _matchmakingPool.Place(repeatedSearch);
    }

    private void AddFirstSearch()
    {
        var firstSearch = new MatchSearch(FirstAccountId, FirstNickname, ModeStatistic.DefaultEloRating, _classicChoice, _startedAt);
        _matchmakingPool.Place(firstSearch);
    }

    private void AddSearch(int accountId, string nickname, SearchChoice choice)
    {
        var matchSearch = new MatchSearch(accountId, nickname, ModeStatistic.DefaultEloRating, choice, _startedAt);
        _matchmakingPool.Place(matchSearch);
    }

    private void AddSearchWithElo(int accountId, string nickname, short eloRating, DateTime startedAt)
    {
        var matchSearch = new MatchSearch(accountId, nickname, eloRating, _classicChoice, startedAt);
        _matchmakingPool.Place(matchSearch);
    }

    private void AddFourPlayerSearch(int accountId, string nickname, short eloRating, DateTime startedAt)
    {
        var matchSearch = new MatchSearch(accountId, nickname, eloRating, _fourPlayersChoice, startedAt);
        _matchmakingPool.Place(matchSearch);
    }

    private void AddSecondSearch(DateTime startedAt)
    {
        var secondSearch = new MatchSearch(SecondAccountId, SecondNickname, ModeStatistic.DefaultEloRating, _classicChoice, startedAt);
        _matchmakingPool.Place(secondSearch);
    }
}
