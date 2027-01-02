using System;
using Bastion.Contracts.Matchmaking;
using Bastion.Contracts.Sessions;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matchmaking;
using Bastion.Server.Application.Matchmaking.Search;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Matchmaking;
using Bastion.Server.Host.Tests.Fakes;
using CoreWCF;
using NSubstitute;
using Xunit;

namespace Bastion.Server.Host.Tests.Matchmaking;

public sealed class TestMatchmakingService
{
    private const string SessionToken = "open-session-token";
    private const byte ClockMinutes = 5;
    private const SearchGameMode UnknownGameMode = (SearchGameMode)99;
    private const SearchRejection UnknownRejection = (SearchRejection)99;

    private static readonly DateTime _now = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);
    private static readonly SearchOptions _options = new()
    {
        GameMode = SearchGameMode.Classic,
        ClockMinutes = ClockMinutes,
    };

    private readonly IMatchSearchService _matchSearchService = Substitute.For<IMatchSearchService>();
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

        _matchSearchService.Received(1).StartSearch(
            Arg.Any<string>(),
            Arg.Is<SearchChoice>(choice => choice.GameModeCode == expectedCode),
            Arg.Any<DateTime>());
    }

    [Fact]
    public void StartSearch_Options_StartsWithSameTokenChoiceAndClockTime()
    {
        var expectedChoice = new SearchChoice(GameModeCode.Classic, ClockMinutes);

        _matchmakingService.StartSearch(SessionToken, _options);

        _matchSearchService.Received(1).StartSearch(SessionToken, expectedChoice, _now);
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
        _matchSearchService
            .WhenForAnyArgs(service => service.StartSearch(default!, default!, default))
            .Throw(new InvalidSessionException());

        Action startSearch = () => _matchmakingService.StartSearch(SessionToken, _options);

        Assert.Throws<FaultException<InvalidSessionFault>>(startSearch);
    }

    [Fact]
    public void StartSearch_GuestAccount_ThrowsGuestAccountRejection()
    {
        _matchSearchService
            .WhenForAnyArgs(service => service.StartSearch(default!, default!, default))
            .Throw(new GuestAccountException());

        Action startSearch = () => _matchmakingService.StartSearch(SessionToken, _options);

        Assert.Equal(SearchRejectionReason.GuestAccount, RecordRejectionReason(startSearch));
    }

    [Theory]
    [MemberData(nameof(Rejections))]
    public void StartSearch_Rejected_ThrowsSameReason(SearchRejection rejection, SearchRejectionReason expectedReason)
    {
        _matchSearchService
            .WhenForAnyArgs(service => service.StartSearch(default!, default!, default))
            .Throw(new SearchRejectedException(rejection));

        Action startSearch = () => _matchmakingService.StartSearch(SessionToken, _options);

        Assert.Equal(expectedReason, RecordRejectionReason(startSearch));
    }

    [Fact]
    public void StartSearch_UnknownRejection_ThrowsArgumentOutOfRangeException()
    {
        _matchSearchService
            .WhenForAnyArgs(service => service.StartSearch(default!, default!, default))
            .Throw(new SearchRejectedException(UnknownRejection));

        Action startSearch = () => _matchmakingService.StartSearch(SessionToken, _options);

        Assert.Throws<ArgumentOutOfRangeException>(startSearch);
    }

    [Fact]
    public void StartSearch_DatabaseFailure_LeavesFailureToFaultHandler()
    {
        _matchSearchService
            .WhenForAnyArgs(service => service.StartSearch(default!, default!, default))
            .Throw(new FakeDbException());

        Action startSearch = () => _matchmakingService.StartSearch(SessionToken, _options);

        Assert.Throws<FakeDbException>(startSearch);
    }

    [Fact]
    public void CancelSearch_SessionToken_CancelsWithSameTokenAndClockTime()
    {
        _matchmakingService.CancelSearch(SessionToken);

        _matchSearchService.Received(1).CancelSearch(SessionToken, _now);
    }

    [Fact]
    public void CancelSearch_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action cancelSearch = () => _matchmakingService.CancelSearch(null);

        Assert.Throws<FaultException<InvalidSessionFault>>(cancelSearch);
    }

    [Fact]
    public void CancelSearch_InvalidSession_ThrowsInvalidSessionFault()
    {
        _matchSearchService
            .WhenForAnyArgs(service => service.CancelSearch(default!, default))
            .Throw(new InvalidSessionException());
        Action cancelSearch = () => _matchmakingService.CancelSearch(SessionToken);

        Assert.Throws<FaultException<InvalidSessionFault>>(cancelSearch);
    }

    [Fact]
    public void ConfirmPresence_SessionToken_ConfirmsWithSameTokenAndClockTime()
    {
        _matchmakingService.ConfirmPresence(SessionToken);

        _matchSearchService.Received(1).ConfirmPresence(SessionToken, _now);
    }

    [Fact]
    public void ConfirmPresence_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action confirmPresence = () => _matchmakingService.ConfirmPresence(null);

        Assert.Throws<FaultException<InvalidSessionFault>>(confirmPresence);
    }

    [Fact]
    public void ConfirmPresence_InvalidSession_ThrowsInvalidSessionFault()
    {
        _matchSearchService
            .WhenForAnyArgs(service => service.ConfirmPresence(default!, default))
            .Throw(new InvalidSessionException());
        Action confirmPresence = () => _matchmakingService.ConfirmPresence(SessionToken);

        Assert.Throws<FaultException<InvalidSessionFault>>(confirmPresence);
    }

    private static SearchRejectionReason? RecordRejectionReason(Action operation)
    {
        Exception? exception = Record.Exception(operation);
        var rejection = exception as FaultException<SearchRejectedFault>;
        return rejection?.Detail.Reason;
    }
}
