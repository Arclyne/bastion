using System;
using Bastion.Contracts.Matchmaking;
using Bastion.Contracts.Sessions;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matchmaking;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Matchmaking;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Matchmaking;
using Bastion.Server.Host.Tests.Fakes;
using CoreWCF;
using Xunit;

namespace Bastion.Server.Host.Tests.Matchmaking;

public sealed class TestMatchmakingService
{
    private const string SessionToken = "open-session-token";
    private const byte ClockMinutes = 5;
    private const int NoCalls = 0;
    private const int OneCall = 1;
    private const SearchGameMode UnknownGameMode = (SearchGameMode)99;
    private const SearchRejection UnknownRejection = (SearchRejection)99;

    private static readonly DateTime _now = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);
    private static readonly SearchOptions _options = new()
    {
        GameMode = SearchGameMode.Classic,
        ClockMinutes = ClockMinutes,
    };

    private readonly FakeMatchSearchService _matchSearchService = new();
    private readonly MatchmakingService _matchmakingService;

    public TestMatchmakingService()
    {
        var clock = new FixedTimeProvider(_now);
        _matchmakingService = new MatchmakingService(_matchSearchService, clock);
    }

    public static TheoryData<SearchGameMode, GameModeCode> GameModes => new()
    {
        { SearchGameMode.Classic, GameModeCode.Classic },
        { SearchGameMode.FourPlayers, GameModeCode.FourPlayers },
        { SearchGameMode.Quick, GameModeCode.Quick },
    };

    public static TheoryData<SearchRejection, SearchRejectionReason> Rejections => new()
    {
        { SearchRejection.NotificationsUnavailable, SearchRejectionReason.NotificationsUnavailable },
        { SearchRejection.UnfinishedMatch, SearchRejectionReason.UnfinishedMatch },
        { SearchRejection.InRoom, SearchRejectionReason.InRoom },
        { SearchRejection.InvalidChoice, SearchRejectionReason.InvalidOptions },
    };

    [Theory]
    [MemberData(nameof(GameModes))]
    public void StartSearch_GameMode_AsksForItsGameModeCode(SearchGameMode gameMode, GameModeCode expectedCode)
    {
        var options = new SearchOptions { GameMode = gameMode, ClockMinutes = ClockMinutes };

        _matchmakingService.StartSearch(SessionToken, options);

        Assert.Equal(expectedCode, _matchSearchService.ReceivedChoice.GameModeCode);
    }

    [Fact]
    public void StartSearch_Options_StartsWithSameTokenChoiceAndClockTime()
    {
        var expectedChoice = new SearchChoice(GameModeCode.Classic, ClockMinutes);

        _matchmakingService.StartSearch(SessionToken, _options);

        Assert.Equal((SessionToken, expectedChoice, _now, OneCall), SummarizeStartRequest());
    }

    [Fact]
    public void StartSearch_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action startSearch = () => _matchmakingService.StartSearch(null, _options);

        Assert.Throws<FaultException<InvalidSessionFault>>(startSearch);
    }

    [Fact]
    public void StartSearch_NullOptions_ThrowsInvalidOptionsRejection()
    {
        Action startSearch = () => _matchmakingService.StartSearch(SessionToken, null);

        Assert.Equal(SearchRejectionReason.InvalidOptions, RecordRejectionReason(startSearch));
    }

    [Fact]
    public void StartSearch_UnknownGameMode_ThrowsInvalidOptionsRejection()
    {
        var options = new SearchOptions { GameMode = UnknownGameMode, ClockMinutes = ClockMinutes };

        Action startSearch = () => _matchmakingService.StartSearch(SessionToken, options);

        Assert.Equal(SearchRejectionReason.InvalidOptions, RecordRejectionReason(startSearch));
    }

    [Fact]
    public void StartSearch_InvalidSession_ThrowsInvalidSessionFault()
    {
        _matchSearchService.Failure = new InvalidSessionException();

        Action startSearch = () => _matchmakingService.StartSearch(SessionToken, _options);

        Assert.Throws<FaultException<InvalidSessionFault>>(startSearch);
    }

    [Fact]
    public void StartSearch_GuestAccount_ThrowsGuestAccountRejection()
    {
        _matchSearchService.Failure = new GuestAccountException();

        Action startSearch = () => _matchmakingService.StartSearch(SessionToken, _options);

        Assert.Equal(SearchRejectionReason.GuestAccount, RecordRejectionReason(startSearch));
    }

    [Theory]
    [MemberData(nameof(Rejections))]
    public void StartSearch_Rejected_ThrowsSameReason(SearchRejection rejection, SearchRejectionReason expectedReason)
    {
        _matchSearchService.Failure = new SearchRejectedException(rejection);

        Action startSearch = () => _matchmakingService.StartSearch(SessionToken, _options);

        Assert.Equal(expectedReason, RecordRejectionReason(startSearch));
    }

    [Fact]
    public void StartSearch_UnknownRejection_ThrowsArgumentOutOfRangeException()
    {
        _matchSearchService.Failure = new SearchRejectedException(UnknownRejection);

        Action startSearch = () => _matchmakingService.StartSearch(SessionToken, _options);

        Assert.Throws<ArgumentOutOfRangeException>(startSearch);
    }

    [Fact]
    public void StartSearch_MatchRepositoryFailure_ThrowsUntypedFault()
    {
        _matchSearchService.Failure = new MatchRepositoryException();

        Action startSearch = () => _matchmakingService.StartSearch(SessionToken, _options);

        Assert.Throws<FaultException>(startSearch);
    }

    [Fact]
    public void StartSearch_DatabaseFailure_ThrowsUntypedFault()
    {
        _matchSearchService.Failure = new FakeDbException();

        Action startSearch = () => _matchmakingService.StartSearch(SessionToken, _options);

        Assert.Throws<FaultException>(startSearch);
    }

    [Fact]
    public void StartSearch_DatabaseFailure_KeepsDatabaseMessageOut()
    {
        _matchSearchService.Failure = new FakeDbException();
        Action startSearch = () => _matchmakingService.StartSearch(SessionToken, _options);

        Exception? exception = Record.Exception(startSearch);

        Assert.DoesNotContain(FakeDbException.UnreachableDatabaseMessage, exception?.Message);
    }

    [Fact]
    public void CancelSearch_SessionToken_CancelsWithSameTokenAndClockTime()
    {
        _matchmakingService.CancelSearch(SessionToken);

        Assert.Equal((SessionToken, _now, OneCall), SummarizeCancelRequest());
    }

    [Fact]
    public void CancelSearch_NullSessionToken_DoesNotAskApplication()
    {
        _matchmakingService.CancelSearch(null);

        Assert.Equal(NoCalls, _matchSearchService.CancelCallCount);
    }

    [Fact]
    public void CancelSearch_InvalidSession_ThrowsNothing()
    {
        _matchSearchService.Failure = new InvalidSessionException();
        Action cancelSearch = () => _matchmakingService.CancelSearch(SessionToken);

        Exception? exception = Record.Exception(cancelSearch);

        Assert.Null(exception);
    }

    [Fact]
    public void CancelSearch_DatabaseFailure_ThrowsNothing()
    {
        _matchSearchService.Failure = new FakeDbException();
        Action cancelSearch = () => _matchmakingService.CancelSearch(SessionToken);

        Exception? exception = Record.Exception(cancelSearch);

        Assert.Null(exception);
    }

    [Fact]
    public void ConfirmPresence_SessionToken_ConfirmsWithSameTokenAndClockTime()
    {
        _matchmakingService.ConfirmPresence(SessionToken);

        Assert.Equal((SessionToken, _now, OneCall), SummarizeConfirmRequest());
    }

    [Fact]
    public void ConfirmPresence_NullSessionToken_DoesNotAskApplication()
    {
        _matchmakingService.ConfirmPresence(null);

        Assert.Equal(NoCalls, _matchSearchService.ConfirmCallCount);
    }

    [Fact]
    public void ConfirmPresence_InvalidSession_ThrowsNothing()
    {
        _matchSearchService.Failure = new InvalidSessionException();
        Action confirmPresence = () => _matchmakingService.ConfirmPresence(SessionToken);

        Exception? exception = Record.Exception(confirmPresence);

        Assert.Null(exception);
    }

    [Fact]
    public void ConfirmPresence_DatabaseFailure_ThrowsNothing()
    {
        _matchSearchService.Failure = new FakeDbException();
        Action confirmPresence = () => _matchmakingService.ConfirmPresence(SessionToken);

        Exception? exception = Record.Exception(confirmPresence);

        Assert.Null(exception);
    }

    private static SearchRejectionReason? RecordRejectionReason(Action operation)
    {
        Exception? exception = Record.Exception(operation);
        var rejection = exception as FaultException<SearchRejectedFault>;
        return rejection?.Detail.Reason;
    }

    private (string, SearchChoice, DateTime, int) SummarizeStartRequest()
    {
        return (_matchSearchService.ReceivedSessionToken, _matchSearchService.ReceivedChoice, _matchSearchService.ReceivedNow, _matchSearchService.StartCallCount);
    }

    private (string, DateTime, int) SummarizeCancelRequest()
    {
        return (_matchSearchService.ReceivedSessionToken, _matchSearchService.ReceivedNow, _matchSearchService.CancelCallCount);
    }

    private (string, DateTime, int) SummarizeConfirmRequest()
    {
        return (_matchSearchService.ReceivedSessionToken, _matchSearchService.ReceivedNow, _matchSearchService.ConfirmCallCount);
    }
}
