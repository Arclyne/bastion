using System;
using System.Collections.Generic;
using System.Threading;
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
using TimerSchedule = (System.TimeSpan DueTime, System.TimeSpan Period);

namespace Bastion.Client.Tests.Screens.MainMenu;

public sealed class TestMainMenuViewModel : IDisposable
{
    private const string SessionToken = "session-token";
    private const string PreferredLanguage = "es-MX";
    private const string GuestNickname = "Guest#7";

    private const int NoReconnections = 0;
    private const int OneReconnection = 1;
    private const int WaitStepMilliseconds = 10;
    private const int SettlingMilliseconds = 100;
    private const int MaximumWaitSteps = 200;
    private const int ThreeLeaderboardRequests = 3;
    private const int OneRejoin = 1;
    private const int OneLookup = 1;
    private const int TwoLookups = 2;
    private const int OneDeparture = 1;
    private const int OneSessionEnd = 1;

    private static readonly TimeSpan _firstRetryDelay = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan _checkInterval = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(5);
    private static readonly DateTimeOffset _now = new(2026, 11, 19, 18, 0, 0, TimeSpan.Zero);

    private readonly FakeMatchClient _matchClient = new();
    private readonly FakeNotificationClient _notificationClient = new();
    private readonly FakeLeaderboardClient _leaderboardClient = new();
    private readonly ManualTimeProvider _timeProvider = new(_now);
    private readonly JoinedMatch _joinedMatch = JoinedMatchSampleFactory.CreateWithOwnTurnOrder(Match.FirstTurnOrder);
    private readonly List<MainMenuViewModel> _guestViewModels = [];
    private readonly LeaderboardViewModel _leaderboard;
    private readonly MainMenuViewModel _viewModel;
    private int _departureCount;
    private int _reconnectionCount;
    private int _sessionEndCount;
    private RejoinedMatch? _resumedMatch;

    public TestMainMenuViewModel()
    {
        var session = new LoggedInSession(SessionToken, JoinedMatchSampleFactory.OwnNickname, PreferredLanguage);
        var photos = new ProfilePhotoCache(session, new FakeProfileClient());
        _leaderboard = new LeaderboardViewModel(session, _leaderboardClient, photos);
        _viewModel = CreateViewModel(session, _leaderboard);
    }

    public static TheoryData<Exception> TemporaryFailures { get; } =
    [
        new ServerUnreachableException(),
        new ConnectionLostException(),
        new ServerErrorException(),
    ];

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
    public async Task ConnectNotifications_ServerBack_ReportsTheReconnection()
    {
        _viewModel.Reconnected += HandleReconnected;
        _notificationClient.ConnectFailure = new ServerUnreachableException();
        await _viewModel.ConnectNotifications();
        _notificationClient.ConnectFailure = null;

        await _viewModel.ConnectNotifications();

        Assert.Equal(OneReconnection, _reconnectionCount);
    }

    [Fact]
    public async Task ConnectNotifications_MenuClosedMeanwhile_ReportsNoReconnection()
    {
        _viewModel.Reconnected += HandleReconnected;
        _notificationClient.ConnectFailure = new ServerUnreachableException();
        await _viewModel.ConnectNotifications();
        _notificationClient.ConnectFailure = null;
        _notificationClient.ConnectFinished = _viewModel.Dispose;

        await _viewModel.ConnectNotifications();

        Assert.Equal(NoReconnections, _reconnectionCount);
    }

    [Fact]
    public async Task ConnectNotifications_FirstConnection_ReportsNoReconnection()
    {
        _viewModel.Reconnected += HandleReconnected;

        await _viewModel.ConnectNotifications();

        Assert.Equal(NoReconnections, _reconnectionCount);
    }

    [Fact]
    public async Task ConnectNotifications_ServerBackWithMatchInProgress_ShowsTheMatch()
    {
        _notificationClient.ConnectFailure = new ServerUnreachableException();
        await _viewModel.ConnectNotifications();
        _notificationClient.ConnectFailure = null;
        GiveOngoingMatch();

        _ = _viewModel.ConnectNotifications();
        await WaitUntilMatchIsShown();

        Assert.True(_viewModel.HasOngoingMatch);
    }

    [Fact]
    public async Task ConnectNotifications_ServerBackWithoutMatch_ShowsNoMatch()
    {
        _notificationClient.ConnectFailure = new ServerUnreachableException();
        await _viewModel.ConnectNotifications();
        _notificationClient.ConnectFailure = null;

        await _viewModel.ConnectNotifications();

        Assert.False(_viewModel.HasOngoingMatch);
    }

    [Fact]
    public async Task ConnectNotifications_ServerBack_LooksForTheMatchOnce()
    {
        _notificationClient.ConnectFailure = new ServerUnreachableException();
        await _viewModel.ConnectNotifications();
        _notificationClient.ConnectFailure = null;

        await _viewModel.ConnectNotifications();

        Assert.Equal(OneLookup, _matchClient.LookupCount);
    }

    [Fact]
    public async Task ConnectNotifications_ServerBackWithMatchInProgress_ReportsTheMatch()
    {
        var matchReport = new TaskCompletionSource();
        _viewModel.OngoingMatchFound += (_, _) => matchReport.TrySetResult();
        _notificationClient.ConnectFailure = new ServerUnreachableException();
        await _viewModel.ConnectNotifications();
        _notificationClient.ConnectFailure = null;
        GiveOngoingMatch();

        _ = _viewModel.ConnectNotifications();
        await matchReport.Task.WaitAsync(_patience, TestContext.Current.CancellationToken);

        Assert.True(matchReport.Task.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task ConnectNotifications_ServerBackWithoutMatch_ReportsNoMatch()
    {
        bool isMatchReported = false;
        _viewModel.OngoingMatchFound += (_, _) => isMatchReported = true;
        _notificationClient.ConnectFailure = new ServerUnreachableException();
        await _viewModel.ConnectNotifications();
        _notificationClient.ConnectFailure = null;

        await _viewModel.ConnectNotifications();

        Assert.False(isMatchReported);
    }

    [Fact]
    public async Task ConnectNotifications_FirstConnection_LooksForNoMatch()
    {
        await _viewModel.ConnectNotifications();

        Assert.Equal(0, _matchClient.LookupCount);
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
    public async Task ConnectNotifications_ServerBackWithFailedLeaderboard_ReloadsLeaderboard()
    {
        await _leaderboard.Open();
        _leaderboardClient.PageFailure = new ConnectionLostException();
        await _leaderboard.Reload();
        _leaderboardClient.PageFailure = null;
        _notificationClient.ConnectFailure = new ServerUnreachableException();
        await _viewModel.ConnectNotifications();
        _notificationClient.ConnectFailure = null;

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
    public async Task Disconnected_ClosedWithTheAttemptQueued_ConnectsNothing()
    {
        var uiContext = new QueuedUiContext();
        var session = new LoggedInSession(SessionToken, JoinedMatchSampleFactory.OwnNickname, PreferredLanguage);
        Func<MainMenuViewModel> createViewModel = () => BuildViewModel(session, _leaderboard);
        _viewModel.Dispose();
        using MainMenuViewModel queuedViewModel = uiContext.CreateViewModel(createViewModel);
        _notificationClient.RaiseDisconnected();
        uiContext.RunQueued();
        _timeProvider.Advance(_firstRetryDelay);
        queuedViewModel.Dispose();

        uiContext.RunQueued();
        await Task.Delay(SettlingMilliseconds, TestContext.Current.CancellationToken);

        Assert.Equal(0, _notificationClient.ConnectCount);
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
    public async Task ReturnToOngoingMatch_MissedMatch_ShowsHowItEnded()
    {
        GiveMissedMatch();
        RecordResumedMatch();

        await _viewModel.ReturnToOngoingMatch();

        Assert.Same(_matchClient.Rejoined, _resumedMatch);
    }

    [Fact]
    public async Task ReturnToOngoingMatch_MissedMatch_AsksForThatMatch()
    {
        GiveMissedMatch();

        await _viewModel.ReturnToOngoingMatch();

        Assert.Equal(JoinedMatchSampleFactory.MatchId, _matchClient.RejoinedMatchId);
    }

    [Fact]
    public async Task ReturnToOngoingMatch_MissedMatchUnanswered_AsksOnce()
    {
        GiveMissedMatch();
        _matchClient.RejoinFailure = new ServerUnreachableException();

        await _viewModel.ReturnToOngoingMatch();

        Assert.Equal(OneRejoin, _matchClient.RejoinCount);
    }

    [Fact]
    public async Task WatchOngoingMatch_MissedMatch_AnnouncesIt()
    {
        GiveMissedMatch();
        bool isAnnounced = false;
        _viewModel.MatchMissed += (_, _) => isAnnounced = true;

        await _viewModel.WatchOngoingMatch();

        Assert.True(isAnnounced);
    }

    [Fact]
    public async Task WatchOngoingMatch_NothingMissed_AnnouncesNothing()
    {
        bool isAnnounced = false;
        _viewModel.MatchMissed += (_, _) => isAnnounced = true;

        await _viewModel.WatchOngoingMatch();

        Assert.False(isAnnounced);
    }

    [Fact]
    public async Task ShowMissedMatch_MissedMatch_ShowsHowItEnded()
    {
        GiveMissedMatch();
        RecordResumedMatch();
        await _viewModel.WatchOngoingMatch();

        await _viewModel.ShowMissedMatch();

        Assert.Same(_matchClient.Rejoined, _resumedMatch);
    }

    [Fact]
    public async Task ReturnFromMenu_MissedMatch_ShowsHowItEnded()
    {
        GiveMissedMatch();
        RecordResumedMatch();

        await _viewModel.ReturnFromMenu();

        Assert.Same(_matchClient.Rejoined, _resumedMatch);
    }

    [Fact]
    public async Task ReturnFromMenu_MissedMatchUnanswered_TellsThePlayer()
    {
        GiveMissedMatch();
        _matchClient.RejoinFailure = new ServerUnreachableException();

        await _viewModel.ReturnFromMenu();

        Assert.Equal(Strings.OngoingMatchEnded, _viewModel.NoticeText);
    }

    [Fact]
    public async Task ReturnFromMenu_MissedMatch_ShowsNoNotice()
    {
        GiveMissedMatch();

        await _viewModel.ReturnFromMenu();

        Assert.False(_viewModel.HasNotice);
    }

    [Fact]
    public async Task ReturnToOngoingMatch_FirstLookupFails_LooksAgain()
    {
        GiveOngoingMatch();
        _matchClient.Rejoined = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch);
        _matchClient.OngoingMatchFailure = new ServerUnreachableException();
        Task returning = _viewModel.ReturnToOngoingMatch();
        await WaitUntilRetryIsScheduled();
        _matchClient.OngoingMatchFailure = null;

        _timeProvider.Advance(_firstRetryDelay);
        await returning.WaitAsync(_patience, TestContext.Current.CancellationToken);

        Assert.Equal(OneRejoin, _matchClient.RejoinCount);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 4)]
    [InlineData(4, 5)]
    public async Task ReturnToOngoingMatch_LookupKeepsFailing_WaitsALittleLongerEachTime(
        int failedLookups,
        int expectedSeconds)
    {
        _matchClient.OngoingMatchFailure = new ServerUnreachableException();
        _ = _viewModel.ReturnToOngoingMatch();

        await FailLookups(failedLookups);

        var expectedDelay = TimeSpan.FromSeconds(expectedSeconds);
        Assert.Equal((expectedDelay, Timeout.InfiniteTimeSpan), Assert.Single(_timeProvider.ListActiveSchedules()));
    }

    [Theory]
    [MemberData(nameof(TemporaryFailures))]
    public async Task ReturnToOngoingMatch_TemporaryFailure_LooksAgain(Exception failure)
    {
        _matchClient.OngoingMatchFailure = failure;

        _ = _viewModel.ReturnToOngoingMatch();
        await FailLookups(TwoLookups);

        Assert.Equal(TwoLookups, _matchClient.LookupCount);
    }

    [Fact]
    public async Task ConnectNotifications_ChannelLostRightAfterConnecting_StaysOffline()
    {
        _notificationClient.ConnectFinished = _notificationClient.LoseChannelSilently;

        await _viewModel.ConnectNotifications();

        Assert.True(_viewModel.IsOffline);
    }

    [Fact]
    public async Task ReturnToOngoingMatch_ClosedWhileLooking_StopsLooking()
    {
        _matchClient.OngoingMatchFailure = new ServerUnreachableException();
        Task returning = _viewModel.ReturnToOngoingMatch();
        await WaitUntilRetryIsScheduled();
        _viewModel.Dispose();

        _timeProvider.Advance(_firstRetryDelay);
        await returning.WaitAsync(_patience, TestContext.Current.CancellationToken);

        Assert.Equal(OneLookup, _matchClient.LookupCount);
    }

    [Fact]
    public async Task ReturnToOngoingMatch_LookupRejectsTheSession_EndsTheSession()
    {
        _matchClient.OngoingMatchFailure = new InvalidSessionException();
        bool hasSessionEnded = false;
        _viewModel.SessionEnded += (_, _) => hasSessionEnded = true;

        await _viewModel.ReturnToOngoingMatch();

        Assert.True(hasSessionEnded);
    }

    [Fact]
    public async Task ReturnToOngoingMatch_ClosedWhileRejoining_StopsRejoining()
    {
        GiveOngoingMatch();
        _matchClient.RejoinFailure = new ServerUnreachableException();
        Task returning = _viewModel.ReturnToOngoingMatch();
        await WaitUntilRetryIsScheduled();
        _viewModel.Dispose();

        _timeProvider.Advance(_firstRetryDelay);
        await returning.WaitAsync(_patience, TestContext.Current.CancellationToken);

        Assert.Equal(OneRejoin, _matchClient.RejoinCount);
    }

    [Fact]
    public async Task ReturnToOngoingMatch_ClosedBeforeTheRejection_LeavesTheNewSessionOpen()
    {
        GiveOngoingMatch();
        _matchClient.RejoinFailure = new InvalidSessionException();
        _matchClient.RejoinStarted = _viewModel.Dispose;
        bool hasSessionEnded = false;
        _viewModel.SessionEnded += (_, _) => hasSessionEnded = true;

        await _viewModel.ReturnToOngoingMatch();

        Assert.False(hasSessionEnded);
    }

    [Fact]
    public async Task ReturnToOngoingMatch_ClosedBeforeTheAnswer_AnnouncesNothing()
    {
        GiveOngoingMatch();
        _matchClient.Rejoined = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch);
        _matchClient.RejoinStarted = _viewModel.Dispose;
        bool isResumed = false;
        _viewModel.MatchResumed += (_, _) => isResumed = true;

        await _viewModel.ReturnToOngoingMatch();

        Assert.False(isResumed);
    }

    [Fact]
    public async Task ConnectNotifications_ClosedBeforeTheRejection_LeavesTheNewSessionOpen()
    {
        _notificationClient.ConnectFailure = new InvalidSessionException();
        _notificationClient.ConnectStarted = _viewModel.Dispose;
        bool hasSessionEnded = false;
        _viewModel.SessionEnded += (_, _) => hasSessionEnded = true;

        await _viewModel.ConnectNotifications();

        Assert.False(hasSessionEnded);
    }

    [Fact]
    public async Task RestoreNotifications_ChannelLost_ConnectsAgain()
    {
        _notificationClient.IsConnected = false;

        await _viewModel.RestoreNotifications();

        Assert.Equal(1, _notificationClient.ConnectCount);
    }

    [Fact]
    public async Task RestoreNotifications_Connected_KeepsTheChannel()
    {
        _notificationClient.IsConnected = true;

        await _viewModel.RestoreNotifications();

        Assert.Equal(0, _notificationClient.ConnectCount);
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
    public async Task LeaveSession_WhileReconnecting_StopsReconnecting()
    {
        _notificationClient.RaiseDisconnected();

        _viewModel.LeaveSession();
        _timeProvider.Advance(_firstRetryDelay);
        await Task.Delay(SettlingMilliseconds, TestContext.Current.CancellationToken);

        Assert.Equal(0, _notificationClient.ConnectCount);
    }

    [Fact]
    public async Task LeaveSession_WhileReturningToMatch_StopsRejoining()
    {
        GiveOngoingMatch();
        _matchClient.RejoinFailure = new ServerUnreachableException();
        Task returning = _viewModel.ReturnToOngoingMatch();
        await WaitUntilRetryIsScheduled();

        _viewModel.LeaveSession();
        _timeProvider.Advance(_firstRetryDelay);
        await returning.WaitAsync(_patience, TestContext.Current.CancellationToken);

        Assert.Equal(OneRejoin, _matchClient.RejoinCount);
    }

    [Fact]
    public void LeaveSession_Twice_AnnouncesOneDeparture()
    {
        _viewModel.SessionLeft += HandleSessionLeft;

        _viewModel.LeaveSession();
        _viewModel.LeaveSession();

        Assert.Equal(OneDeparture, _departureCount);
    }

    [Fact]
    public void LeaveSession_MenuClosed_AnnouncesNothing()
    {
        _viewModel.SessionLeft += HandleSessionLeft;
        _viewModel.Dispose();

        _viewModel.LeaveSession();

        Assert.Equal(0, _departureCount);
    }

    [Fact]
    public async Task LeaveSession_WhileWatchingTheMatch_StopsChecking()
    {
        GiveOngoingMatch();
        Task watching = _viewModel.WatchOngoingMatch();
        await WaitUntilRetryIsScheduled();

        _viewModel.LeaveSession();
        _timeProvider.Advance(_checkInterval);
        await watching.WaitAsync(_patience, TestContext.Current.CancellationToken);

        Assert.Equal(OneLookup, _matchClient.LookupCount);
    }

    [Fact]
    public void LeaveSessionKey_RegisteredSession_NamesTheLogout()
    {
        Assert.Equal(nameof(Strings.SettingsLogoutButton), _viewModel.LeaveSessionKey);
    }

    [Fact]
    public void LeaveSessionKey_GuestSession_NamesTheExit()
    {
        MainMenuViewModel viewModel = CreateGuestViewModel();

        Assert.Equal(nameof(Strings.CommonExitButton), viewModel.LeaveSessionKey);
    }

    [Fact]
    public async Task WatchOngoingMatch_MatchInProgress_ShowsTheMatch()
    {
        GiveOngoingMatch();

        _ = _viewModel.WatchOngoingMatch();
        await WaitUntilRetryIsScheduled();

        Assert.True(_viewModel.HasOngoingMatch);
    }

    [Fact]
    public async Task WatchOngoingMatch_NoMatch_ShowsNothing()
    {
        await _viewModel.WatchOngoingMatch().WaitAsync(_patience, TestContext.Current.CancellationToken);

        Assert.False(_viewModel.HasOngoingMatch);
    }

    [Fact]
    public async Task WatchOngoingMatch_MatchInProgress_ChecksEveryThirtySeconds()
    {
        GiveOngoingMatch();

        _ = _viewModel.WatchOngoingMatch();
        await WaitUntilRetryIsScheduled();

        TimerSchedule[] expectedSchedules = [(_checkInterval, Timeout.InfiniteTimeSpan)];
        Assert.Equal(expectedSchedules, _timeProvider.ListActiveSchedules());
    }

    [Fact]
    public async Task WatchOngoingMatch_MatchEndsElsewhere_HidesTheMatch()
    {
        GiveOngoingMatch();
        Task watching = _viewModel.WatchOngoingMatch();
        await WaitUntilRetryIsScheduled();
        _matchClient.OngoingMatch = FoundOngoingMatch.None;

        _timeProvider.Advance(_checkInterval);
        await watching.WaitAsync(_patience, TestContext.Current.CancellationToken);

        Assert.False(_viewModel.HasOngoingMatch);
    }

    [Fact]
    public async Task WatchOngoingMatch_MatchStillInProgress_KeepsChecking()
    {
        GiveOngoingMatch();
        _ = _viewModel.WatchOngoingMatch();
        await WaitUntilRetryIsScheduled();

        _timeProvider.Advance(_checkInterval);
        await WaitUntilRetryIsScheduled();

        Assert.Equal(TwoLookups, _matchClient.LookupCount);
    }

    [Fact]
    public async Task WatchOngoingMatch_MenuClosed_StopsChecking()
    {
        GiveOngoingMatch();
        Task watching = _viewModel.WatchOngoingMatch();
        await WaitUntilRetryIsScheduled();
        _viewModel.Dispose();

        _timeProvider.Advance(_checkInterval);
        await watching.WaitAsync(_patience, TestContext.Current.CancellationToken);

        Assert.Equal(OneLookup, _matchClient.LookupCount);
    }

    [Fact]
    public void ReportUnfinishedMatch_Always_OpensTheDialog()
    {
        _ = _viewModel.ReportUnfinishedMatch();

        Assert.True(_viewModel.IsOngoingMatchDialogOpen);
    }

    [Fact]
    public void ReportUnfinishedMatch_Always_ShowsTheMatch()
    {
        _ = _viewModel.ReportUnfinishedMatch();

        Assert.True(_viewModel.HasOngoingMatch);
    }

    [Fact]
    public async Task ReportUnfinishedMatch_AlreadyWatching_KeepsOneCheck()
    {
        GiveOngoingMatch();
        _ = _viewModel.WatchOngoingMatch();
        await WaitUntilRetryIsScheduled();

        _ = _viewModel.ReportUnfinishedMatch();

        Assert.Single(_timeProvider.ListActiveSchedules());
    }

    [Fact]
    public async Task ReportUnfinishedMatch_PreviousMatchEnded_ChecksAgain()
    {
        GiveOngoingMatch();
        Task watching = _viewModel.WatchOngoingMatch();
        await WaitUntilRetryIsScheduled();
        _matchClient.OngoingMatch = FoundOngoingMatch.None;
        _timeProvider.Advance(_checkInterval);
        await watching.WaitAsync(_patience, TestContext.Current.CancellationToken);

        _ = _viewModel.ReportUnfinishedMatch();

        Assert.Single(_timeProvider.ListActiveSchedules());
    }

    [Fact]
    public void CloseOngoingMatchDialog_Open_ClosesTheDialog()
    {
        _ = _viewModel.ReportUnfinishedMatch();

        _viewModel.CloseOngoingMatchDialog();

        Assert.False(_viewModel.IsOngoingMatchDialogOpen);
    }

    [Fact]
    public void CloseOngoingMatchDialog_Open_KeepsShowingTheMatch()
    {
        _ = _viewModel.ReportUnfinishedMatch();

        _viewModel.CloseOngoingMatchDialog();

        Assert.True(_viewModel.HasOngoingMatch);
    }

    [Fact]
    public async Task ReturnFromMenu_MatchInProgress_AnnouncesTheRejoinedMatch()
    {
        GiveOngoingMatch();
        _matchClient.Rejoined = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch);
        _viewModel.MatchResumed += HandleMatchResumed;

        await _viewModel.ReturnFromMenu();

        Assert.Same(_matchClient.Rejoined, _resumedMatch);
    }

    [Fact]
    public async Task ReturnFromMenu_DialogOpen_ClosesTheDialog()
    {
        _ = _viewModel.ReportUnfinishedMatch();

        await _viewModel.ReturnFromMenu();

        Assert.False(_viewModel.IsOngoingMatchDialogOpen);
    }

    [Fact]
    public async Task ReturnFromMenu_MatchAlreadyOver_TellsThePlayer()
    {
        await _viewModel.ReturnFromMenu();

        Assert.Equal(Strings.OngoingMatchEnded, _viewModel.NoticeText);
    }

    [Fact]
    public async Task ReturnFromMenu_MatchAlreadyOver_HidesTheMatch()
    {
        _ = _viewModel.ReportUnfinishedMatch();

        await _viewModel.ReturnFromMenu();

        Assert.False(_viewModel.HasOngoingMatch);
    }

    [Fact]
    public async Task ReturnFromMenu_MatchOverWhileRejoining_TellsThePlayer()
    {
        GiveOngoingMatch();
        _matchClient.RejoinFailure = new MatchNotJoinedException();

        await _viewModel.ReturnFromMenu();

        Assert.Equal(Strings.OngoingMatchEnded, _viewModel.NoticeText);
    }

    [Fact]
    public async Task ReturnFromMenu_MatchOverWhileRejoining_HidesTheMatch()
    {
        GiveOngoingMatch();
        _ = _viewModel.ReportUnfinishedMatch();
        _matchClient.RejoinFailure = new MatchNotJoinedException();

        await _viewModel.ReturnFromMenu();

        Assert.False(_viewModel.HasOngoingMatch);
    }

    [Fact]
    public async Task ReturnFromMenu_InvalidSession_EndsTheSession()
    {
        _matchClient.OngoingMatchFailure = new InvalidSessionException();
        _viewModel.SessionEnded += HandleSessionEnded;

        await _viewModel.ReturnFromMenu();

        Assert.Equal(OneSessionEnd, _sessionEndCount);
    }

    [Fact]
    public async Task ReturnFromMenu_InvalidSession_ShowsNoNotice()
    {
        _matchClient.OngoingMatchFailure = new InvalidSessionException();

        await _viewModel.ReturnFromMenu();

        Assert.False(_viewModel.HasNotice);
    }

    [Fact]
    public async Task ReturnFromMenu_LeftWhileLooking_ShowsNoNotice()
    {
        _matchClient.OngoingMatchFailure = new ServerUnreachableException();
        Task returning = _viewModel.ReturnFromMenu();
        await WaitUntilRetryIsScheduled();

        _viewModel.LeaveSession();
        _timeProvider.Advance(_firstRetryDelay);
        await returning.WaitAsync(_patience, TestContext.Current.CancellationToken);

        Assert.False(_viewModel.HasNotice);
    }

    [Fact]
    public async Task ReturnFromMenu_StillLooking_ShowsReturningToMatch()
    {
        _matchClient.OngoingMatchFailure = new ServerUnreachableException();

        _ = _viewModel.ReturnFromMenu();
        await WaitUntilRetryIsScheduled();

        Assert.True(_viewModel.IsReturningToMatch);
    }

    [Fact]
    public async Task ReturnFromMenu_StillLooking_ShowsNoRivals()
    {
        _matchClient.OngoingMatchFailure = new ServerUnreachableException();

        _ = _viewModel.ReturnFromMenu();
        await WaitUntilRetryIsScheduled();

        Assert.False(_viewModel.HasReturningDetail);
    }

    [Fact]
    public async Task ReturnFromMenu_StillRejoining_ShowsTheRivals()
    {
        GiveOngoingMatch();
        _matchClient.RejoinFailure = new ServerUnreachableException();

        _ = _viewModel.ReturnFromMenu();
        await WaitUntilRetryIsScheduled();

        Assert.True(_viewModel.HasReturningDetail);
    }

    [Fact]
    public async Task ReturnFromMenu_ClickedTwice_LooksOnce()
    {
        _matchClient.OngoingMatchFailure = new ServerUnreachableException();
        _ = _viewModel.ReturnFromMenu();
        await WaitUntilRetryIsScheduled();

        await _viewModel.ReturnFromMenu().WaitAsync(_patience, TestContext.Current.CancellationToken);

        Assert.Equal(OneLookup, _matchClient.LookupCount);
    }

    [Fact]
    public async Task ReturnFromMenu_Finished_HidesReturningToMatch()
    {
        await _viewModel.ReturnFromMenu();

        Assert.False(_viewModel.IsReturningToMatch);
    }

    [Fact]
    public async Task ReturnFromMenu_PreviousNotice_ClearsTheNotice()
    {
        await _viewModel.ReturnFromMenu();
        _matchClient.OngoingMatchFailure = new ServerUnreachableException();

        _ = _viewModel.ReturnFromMenu();
        await WaitUntilRetryIsScheduled();

        Assert.False(_viewModel.HasNotice);
    }

    [Fact]
    public async Task DismissNotice_NoticeShown_HidesTheNotice()
    {
        await _viewModel.ReturnFromMenu();

        _viewModel.DismissNotice();

        Assert.False(_viewModel.HasNotice);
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
        Func<MainMenuViewModel> createViewModel = () => BuildViewModel(session, leaderboard);
        return InlineUiContext.CreateViewModel(createViewModel);
    }

    private MainMenuViewModel BuildViewModel(LoggedInSession session, LeaderboardViewModel leaderboard)
    {
        var matchHistory = new MatchHistoryViewModel(
            session,
            Substitute.For<IMatchHistoryClient>(),
            _timeProvider);
        return new MainMenuViewModel(
            session,
            _notificationClient,
            _matchClient,
            leaderboard,
            matchHistory,
            _timeProvider);
    }

    private async Task WaitUntilConnected()
    {
        for (int step = 0; step < MaximumWaitSteps && _notificationClient.ConnectCount == 0; step++)
        {
            await Task.Delay(WaitStepMilliseconds);
        }
    }

    private async Task WaitUntilMatchIsShown()
    {
        for (int step = 0; step < MaximumWaitSteps && !_viewModel.HasOngoingMatch; step++)
        {
            await Task.Delay(WaitStepMilliseconds);
        }
    }

    private async Task FailLookups(int lookupCount)
    {
        await WaitUntilRetryIsScheduled();
        for (int failedLookups = 1; failedLookups < lookupCount; failedLookups++)
        {
            _timeProvider.Advance(_firstRetryDelay);
            await WaitUntilRetryIsScheduled();
        }
    }

    private async Task WaitUntilRetryIsScheduled()
    {
        for (int step = 0; step < MaximumWaitSteps; step++)
        {
            if (_timeProvider.CountActiveTimers() > 0)
            {
                return;
            }

            await Task.Delay(WaitStepMilliseconds);
        }

        throw new TimeoutException("No retry was scheduled.");
    }

    private void HandleReconnected(object? sender, EventArgs e)
    {
        _reconnectionCount++;
    }

    private void HandleSessionLeft(object? sender, EventArgs e)
    {
        _departureCount++;
    }

    private void HandleSessionEnded(object? sender, EventArgs e)
    {
        _sessionEndCount++;
    }

    private void HandleMatchResumed(object? sender, MatchResumedEventArgs e)
    {
        _resumedMatch = e.RejoinedMatch;
    }

    private void RecordResumedMatch()
    {
        _viewModel.MatchResumed += (_, e) => _resumedMatch = e.RejoinedMatch;
    }

    private void GiveMissedMatch()
    {
        _matchClient.OngoingMatch = new FoundOngoingMatch { MissedMatchId = JoinedMatchSampleFactory.MatchId };
        _matchClient.Rejoined = RejoinedMatchSampleFactory.CreateEndedByRivalClaim(_joinedMatch);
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
