using System;
using System.Linq.Expressions;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matchmaking;
using Bastion.Domain.Statistics;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Matchmaking;
using Bastion.Server.Application.Matchmaking.Creation;
using Bastion.Server.Application.Matchmaking.Pool;
using Bastion.Server.Application.Tests.Fakes;
using NSubstitute;
using Xunit;

namespace Bastion.Server.Application.Tests.Matchmaking;

public sealed class TestMatchmakingDispatcher
{
    private const int FirstAccountId = 1;
    private const int SecondAccountId = 2;
    private const string FirstNickname = "marta_muros";
    private const string SecondNickname = "leo_peon";
    private const int ThirdAccountId = 3;
    private const int FourthAccountId = 4;
    private const string ThirdNickname = "ana_alfil";
    private const string FourthNickname = "rui_torre";
    private const string RepositoryFailureMessage = "The database is not reachable.";

    private static readonly DateTime _startedAt = new(2026, 11, 4, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _presenceCheckAt = _startedAt.Add(MatchmakingPolicy.PresenceCheckInterval);

    private static readonly SearchChoice _classicChoice =
        new(GameModeCode.Classic, MatchmakingPolicy.DefaultClockMinutes);

    private static readonly SearchChoice _quickChoice =
        new(GameModeCode.Quick, MatchmakingPolicy.DefaultClockMinutes);

    private readonly MatchmakingPool _matchmakingPool = new();
    private readonly FakeMatchmakingNotifier _matchmakingNotifier = new();
    private readonly FakeMatchRepository _matchRepository = new();
    private readonly MatchmakingDispatcher _matchmakingDispatcher;

    public TestMatchmakingDispatcher()
    {
        var turnOrderShuffler = new FakeTurnOrderShuffler();
        var rankedMatchCreator = new RankedMatchCreator(
            _matchRepository,
            turnOrderShuffler,
            _matchmakingNotifier,
            _matchmakingPool);
        _matchmakingDispatcher = new MatchmakingDispatcher(_matchmakingPool, _matchmakingNotifier, rankedMatchCreator);
        var firstSearch = new MatchSearch(FirstAccountId, FirstNickname, ModeStatistic.DefaultEloRating, _classicChoice, _startedAt);
        _matchmakingPool.Place(firstSearch);
    }

    [Fact]
    public void ReviewAndNotify_TwoWaitingPlayers_NotifiesMatchFound()
    {
        AddSecondSearch();

        _matchmakingDispatcher.ReviewAndNotify(_startedAt);

        Assert.Single(_matchmakingNotifier.CreatedMatches);
    }

    [Fact]
    public void ReviewAndNotify_MatchNotSavedOnce_KeepsBothWaiting()
    {
        AddSecondSearch();
        var cause = new InvalidOperationException(RepositoryFailureMessage);
        _matchRepository.MatchSaveFailure = new MatchRepositoryException(cause);
        _matchmakingDispatcher.ReviewAndNotify(_startedAt);
        _matchRepository.MatchSaveFailure = null;

        _matchmakingDispatcher.ReviewAndNotify(_startedAt);

        Assert.Single(_matchmakingNotifier.CreatedMatches);
    }

    [Fact]
    public void ReviewAndNotify_MatchNeverSaved_NotifiesMatchCreationFailed()
    {
        AddSecondSearch();
        var cause = new InvalidOperationException(RepositoryFailureMessage);
        _matchRepository.MatchSaveFailure = new MatchRepositoryException(cause);
        for (int review = 0; review < MatchmakingPolicy.MaximumPairingCount; review++)
        {
            _matchmakingDispatcher.ReviewAndNotify(_startedAt);
        }

        _matchmakingDispatcher.ReviewAndNotify(_startedAt);

        SearchEndReason reason = _matchmakingNotifier.EndReasonsByAccountId[FirstAccountId];
        Assert.Equal(SearchEndReason.MatchCreationFailed, reason);
    }

    [Fact]
    public void ReviewAndNotify_OnePairingFailsUnexpectedly_StillCreatesTheOthers()
    {
        IRankedMatchCreator creator = Substitute.For<IRankedMatchCreator>();
        var dispatcher = new MatchmakingDispatcher(_matchmakingPool, _matchmakingNotifier, creator);
        AddSecondSearch();
        AddQuickSearch(ThirdAccountId, ThirdNickname);
        AddQuickSearch(FourthAccountId, FourthNickname);
        Expression<Predicate<MatchPairing>> isClassic = pairing => pairing.Choice == _classicChoice;
        creator
            .When(each => each.CreateMatch(Arg.Is(isClassic), _startedAt))
            .Throw(new InvalidOperationException(RepositoryFailureMessage));
        Action review = () => dispatcher.ReviewAndNotify(_startedAt);

        _ = Record.Exception(review);

        creator.Received(1).CreateMatch(Arg.Is<MatchPairing>(pairing => pairing.Choice == _quickChoice), _startedAt);
    }

    [Fact]
    public void ReviewAndNotify_FifteenMinutesWaiting_RequestsPresence()
    {
        _matchmakingDispatcher.ReviewAndNotify(_presenceCheckAt);

        Assert.Single(_matchmakingNotifier.PresenceRequests);
    }

    [Fact]
    public void ReviewAndNotify_PresenceUnanswered_NotifiesPresenceExpired()
    {
        _matchmakingDispatcher.ReviewAndNotify(_presenceCheckAt);
        DateTime responseDeadline = _presenceCheckAt.Add(MatchmakingPolicy.PresenceResponseWindow);

        _matchmakingDispatcher.ReviewAndNotify(responseDeadline);

        SearchEndReason reason = _matchmakingNotifier.EndReasonsByAccountId[FirstAccountId];
        Assert.Equal(SearchEndReason.PresenceExpired, reason);
    }

    private void AddQuickSearch(int accountId, string nickname)
    {
        var quickSearch = new MatchSearch(
            accountId,
            nickname,
            ModeStatistic.DefaultEloRating,
            _quickChoice,
            _startedAt);
        _matchmakingPool.Place(quickSearch);
    }

    private void AddSecondSearch()
    {
        var secondSearch = new MatchSearch(SecondAccountId, SecondNickname, ModeStatistic.DefaultEloRating, _classicChoice, _startedAt);
        _matchmakingPool.Place(secondSearch);
    }
}
