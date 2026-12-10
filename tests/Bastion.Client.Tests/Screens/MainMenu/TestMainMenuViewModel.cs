using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.MatchHistory;
using Bastion.Client.Networking.Matches;
using Bastion.Client.Networking.Matches.Connection;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens.MainMenu;
using Bastion.Client.Screens.MainMenu.History;
using Bastion.Client.Screens.MainMenu.Leaderboard;
using Bastion.Client.Screens.MainMenu.Profile;
using Bastion.Client.Screens.Matches;
using Bastion.Client.Tests.Fakes;
using Bastion.Client.Tests.Screens.Matches;
using Bastion.Domain.Matches;
using NSubstitute;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu;

public sealed class TestMainMenuViewModel : IDisposable
{
    private const string SessionToken = "session-token";
    private const string PreferredLanguage = "es-MX";
    private const string GuestNickname = "Guest#7";

    private const int WaitStepMilliseconds = 10;
    private const int MaximumWaitSteps = 200;
    private const int ThreeLeaderboardRequests = 3;
    private const int OneRejoin = 1;

    private static readonly TimeSpan _firstRetryDelay = TimeSpan.FromSeconds(2);
    private static readonly DateTimeOffset _now = new(2026, 11, 19, 18, 0, 0, TimeSpan.Zero);

    private readonly FakeMatchClient _matchClient = new();
    private readonly FakeNotificationClient _notificationClient = new();
    private readonly FakeLeaderboardClient _leaderboardClient = new();
    private readonly ManualTimeProvider _timeProvider = new(_now);
    private readonly JoinedMatch _joinedMatch = JoinedMatchSampleFactory.CreateWithOwnTurnOrder(Match.FirstTurnOrder);
    private readonly List<MainMenuViewModel> _guestViewModels = [];
    private readonly LeaderboardViewModel _leaderboard;
    private readonly MainMenuViewModel _viewModel;

    public TestMainMenuViewModel()
    {
        var session = new LoggedInSession(SessionToken, JoinedMatchSampleFactory.OwnNickname, PreferredLanguage);
        var photos = new ProfilePhotoCache(session, new FakeProfileClient());
        _leaderboard = new LeaderboardViewModel(session, _leaderboardClient, photos);
        _viewModel = CreateViewModel(session, _leaderboard);
    }

    public void Dispose()
    {
        _viewModel.Dispose();
        foreach (MainMenuViewModel viewModel in _guestViewModels)
        {
            viewModel.Dispose();
        }
    }

    [Fact]
    public void Disconnected_InMenu_ShowsOffline()
    {
        _notificationClient.RaiseDisconnected();

        Assert.True(_viewModel.IsOffline);
    }

    [Fact]
    public async Task ConnectNotifications_ServerDown_ShowsOffline()
    {
        _notificationClient.ConnectFailure = new ServerUnreachableException();

        await _viewModel.ConnectNotifications();

        Assert.True(_viewModel.IsOffline);
    }

    [Fact]
    public async Task ConnectNotifications_ServerBack_HidesOffline()
    {
        _notificationClient.ConnectFailure = new ServerUnreachableException();
        await _viewModel.ConnectNotifications();
        _notificationClient.ConnectFailure = null;

        await _viewModel.ConnectNotifications();

        Assert.False(_viewModel.IsOffline);
    }

    [Fact]
    public async Task ConnectNotifications_LeaderboardConnectionLost_ReloadsLeaderboard()
    {
        await _leaderboard.Open();
        _leaderboardClient.PageFailure = new ConnectionLostException();
        await _leaderboard.Reload();
        _leaderboardClient.PageFailure = null;

        await _viewModel.ConnectNotifications();

        Assert.Equal(ThreeLeaderboardRequests, _leaderboardClient.Selections.Count);
    }

    [Fact]
    public async Task Disconnected_FirstDelayPassed_ConnectsAgain()
    {
        _notificationClient.RaiseDisconnected();

        _timeProvider.Advance(_firstRetryDelay);

        await WaitUntilConnected();
        Assert.Equal(1, _notificationClient.ConnectCount);
    }

    [Fact]
    public async Task ReturnToOngoingMatch_MatchInProgress_AnnouncesTheRejoinedMatch()
    {
        GiveOngoingMatch();
        _matchClient.Rejoined = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch);
        RejoinedMatch? resumedMatch = null;
        _viewModel.MatchResumed += (_, e) => resumedMatch = e.RejoinedMatch;

        await _viewModel.ReturnToOngoingMatch();

        Assert.Same(_matchClient.Rejoined, resumedMatch);
    }

    [Fact]
    public async Task ReturnToOngoingMatch_MatchInProgress_NamesTheRival()
    {
        GiveOngoingMatch();
        _matchClient.Rejoined = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch);

        await _viewModel.ReturnToOngoingMatch();

        Assert.Contains(JoinedMatchSampleFactory.RivalNickname, _viewModel.ReturningDetailText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReturnToOngoingMatch_MatchInProgress_HidesTheReturnWhenDone()
    {
        GiveOngoingMatch();
        _matchClient.Rejoined = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch);

        await _viewModel.ReturnToOngoingMatch();

        Assert.False(_viewModel.IsReturningToMatch);
    }

    [Fact]
    public async Task ReturnToOngoingMatch_NoMatch_RejoinsNothing()
    {
        await _viewModel.ReturnToOngoingMatch();

        Assert.Equal(0, _matchClient.RejoinCount);
    }

    [Fact]
    public async Task ReturnToOngoingMatch_LookupFails_RejoinsNothing()
    {
        _matchClient.OngoingMatchFailure = new ServerUnreachableException();

        await _viewModel.ReturnToOngoingMatch();

        Assert.Equal(0, _matchClient.RejoinCount);
    }

    [Fact]
    public async Task ConnectNotifications_SessionClosed_EndsTheSession()
    {
        _notificationClient.ConnectFailure = new InvalidSessionException();
        bool hasSessionEnded = false;
        _viewModel.SessionEnded += (_, _) => hasSessionEnded = true;

        await _viewModel.ConnectNotifications();

        Assert.True(hasSessionEnded);
    }

    [Fact]
    public async Task ReturnToOngoingMatch_SessionClosed_StopsRejoining()
    {
        GiveOngoingMatch();
        _matchClient.RejoinFailure = new InvalidSessionException();

        await _viewModel.ReturnToOngoingMatch();

        Assert.Equal(OneRejoin, _matchClient.RejoinCount);
    }

    [Fact]
    public async Task ReturnToOngoingMatch_MatchAlreadyOver_AnnouncesNothing()
    {
        GiveOngoingMatch();
        _matchClient.RejoinFailure = new MatchNotJoinedException();
        bool isResumed = false;
        _viewModel.MatchResumed += (_, _) => isResumed = true;

        await _viewModel.ReturnToOngoingMatch();

        Assert.False(isResumed);
    }

    [Fact]
    public void Constructor_GuestSession_MarksGuest()
    {
        MainMenuViewModel viewModel = CreateGuestViewModel();

        Assert.True(viewModel.IsGuest);
    }

    [Fact]
    public void Constructor_GuestSession_ShowsGuestMarkUnderNickname()
    {
        MainMenuViewModel viewModel = CreateGuestViewModel();

        Assert.Equal(nameof(Strings.MainMenuGuestMark), viewModel.IdentityDetailKey);
    }

    [Fact]
    public void Constructor_RegisteredSession_ShowsClassicModeUnderNickname()
    {
        Assert.Equal(nameof(Strings.MainMenuClassicMode), _viewModel.IdentityDetailKey);
    }

    private MainMenuViewModel CreateGuestViewModel()
    {
        var guestSession = new LoggedInSession(SessionToken, GuestNickname, PreferredLanguage)
        {
            IsGuest = true,
        };
        var guestPhotos = new ProfilePhotoCache(guestSession, new FakeProfileClient());
        var guestLeaderboard = new LeaderboardViewModel(guestSession, _leaderboardClient, guestPhotos);
        MainMenuViewModel guestViewModel = CreateViewModel(guestSession, guestLeaderboard);
        _guestViewModels.Add(guestViewModel);
        return guestViewModel;
    }

    private MainMenuViewModel CreateViewModel(LoggedInSession session, LeaderboardViewModel leaderboard)
    {
        var matchHistory = new MatchHistoryViewModel(session, Substitute.For<IMatchHistoryClient>());
        Func<MainMenuViewModel> createViewModel = () => new MainMenuViewModel(
            session,
            _notificationClient,
            _matchClient,
            leaderboard,
            matchHistory,
            _timeProvider);
        return InlineUiContext.CreateViewModel(createViewModel);
    }

    private async Task WaitUntilConnected()
    {
        for (int step = 0; step < MaximumWaitSteps && _notificationClient.ConnectCount == 0; step++)
        {
            await Task.Delay(WaitStepMilliseconds);
        }
    }

    private void GiveOngoingMatch()
    {
        RejoinedMatch ongoingMatch = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch);
        _matchClient.OngoingMatch = new FoundOngoingMatch
        {
            Match = ongoingMatch,
        };
    }
}
