using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Matches.Closure;
using Bastion.Client.Networking.Matches.Connection;
using Bastion.Client.Networking.Notifications.Matches;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens;
using Bastion.Client.Screens.Matches;
using Bastion.Client.Screens.Matches.Connection;
using Bastion.Client.Tests.Fakes;
using Bastion.Domain.Matches;
using Bastion.Domain.Matches.Boards;
using Xunit;

namespace Bastion.Client.Tests.Screens.Matches;

public sealed class TestMatchConnectionViewModel : IDisposable
{
    private const int OtherMatchId = 40;
    private const int CenterColumnIndex = 4;
    private const int FirstRowIndex = 0;
    private const string HalfMinuteLeftText = "0:30";
    private const int SettlingMilliseconds = 50;
    private const float HalfTheBar = 50;

    private static readonly BoardCoordinates _ownStart = new(CenterColumnIndex, FirstRowIndex);
    private static readonly BoardCoordinates _squareAhead = new(CenterColumnIndex, FirstRowIndex + 1);
    private static readonly DateTimeOffset _startedAt = new(2026, 11, 19, 18, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan _halfMinute = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan _fiftyFiveSeconds = TimeSpan.FromSeconds(55);
    private static readonly TimeSpan _fiftySeconds = TimeSpan.FromSeconds(50);
    private static readonly TimeSpan _fiveSeconds = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan _toastDuration = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan _rivalTick = TimeSpan.FromSeconds(1);

    private readonly FakeMatchClient _matchClient = new();
    private readonly FakeMatchClient _fourPlayerMatchClient = new();
    private readonly List<IDisposable> _fourPlayerViewModels = [];
    private readonly FakeNotificationClient _notificationClient = new();
    private readonly ManualTimeProvider _timeProvider = new(_startedAt);
    private readonly JoinedMatch _joinedMatch = JoinedMatchSampleFactory.CreateWithOwnTurnOrder(Match.FirstTurnOrder);
    private readonly MatchPlayViewModel _matchPlay;
    private readonly MatchConnectionViewModel _connection;

    public TestMatchConnectionViewModel()
    {
        Func<MatchPlayViewModel> createMatchPlay = () => new MatchPlayViewModel(
            _joinedMatch,
            _matchClient,
            _timeProvider);
        _matchPlay = InlineUiContext.CreateViewModel(createMatchPlay);
        Func<MatchConnectionViewModel> createConnection = () => new MatchConnectionViewModel(
            _joinedMatch,
            _matchPlay,
            _notificationClient,
            _matchClient,
            _timeProvider);
        _connection = InlineUiContext.CreateViewModel(createConnection);
    }

    public void Dispose()
    {
        _connection.Dispose();
        _matchPlay.Dispose();
        foreach (IDisposable fourPlayerViewModel in _fourPlayerViewModels)
        {
            fourPlayerViewModel.Dispose();
        }
    }

    [Fact]
    public void Disconnected_DuringMatch_ShowsReconnecting()
    {
        _notificationClient.RaiseDisconnected();

        Assert.True(_connection.IsReconnecting);
    }

    [Fact]
    public void Disconnected_DuringMatch_PutsTheBoardOffline()
    {
        _notificationClient.RaiseDisconnected();

        Assert.True(_matchPlay.IsOffline);
    }

    [Fact]
    public async Task ReconnectNow_ServerBack_HidesReconnecting()
    {
        _matchClient.Rejoined = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch);
        _notificationClient.RaiseDisconnected();

        await _connection.ReconnectNow();

        Assert.False(_connection.IsReconnecting);
    }

    [Fact]
    public async Task ReconnectNow_ServerBack_ConnectsTheNotificationsAgain()
    {
        _matchClient.Rejoined = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch);
        _notificationClient.RaiseDisconnected();

        await _connection.ReconnectNow();

        Assert.Equal(1, _notificationClient.ConnectCount);
    }

    [Fact]
    public async Task ReconnectNow_ServerBack_SaysThePlayerIsBack()
    {
        _matchClient.Rejoined = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch);
        _notificationClient.RaiseDisconnected();

        await _connection.ReconnectNow();

        Assert.Equal((true, Strings.MatchBack), (_connection.HasInformationToast, _connection.ToastText));
    }

    [Fact]
    public async Task ReconnectNow_ServerBack_PutsTheBoardOnline()
    {
        _matchClient.Rejoined = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch);
        _notificationClient.RaiseDisconnected();

        await _connection.ReconnectNow();

        Assert.False(_matchPlay.IsOffline);
    }

    [Fact]
    public async Task ReconnectNow_MatchClaimedWhileAway_ShowsTheEnd()
    {
        _matchClient.Rejoined = RejoinedMatchSampleFactory.CreateEndedByRivalClaim(_joinedMatch);
        _notificationClient.RaiseDisconnected();

        await _connection.ReconnectNow();

        Assert.True(_matchPlay.IsMatchOver);
    }

    [Fact]
    public async Task ReconnectNow_MatchClaimedWhileAway_RemembersThePlayerWasAway()
    {
        _matchClient.Rejoined = RejoinedMatchSampleFactory.CreateEndedByRivalClaim(_joinedMatch);
        _notificationClient.RaiseDisconnected();

        await _connection.ReconnectNow();

        Assert.True(_connection.WasAwayAtEnd(Match.FirstTurnOrder));
    }

    [Fact]
    public void OpponentDisconnected_JoinedMatch_ShowsTheAwayRival()
    {
        _matchClient.RaiseOpponentDisconnected(CreateConnection(JoinedMatchSampleFactory.MatchId));

        Assert.True(_connection.HasAwayRival);
    }

    [Fact]
    public void OpponentDisconnected_OtherMatch_ShowsNoAwayRival()
    {
        _matchClient.RaiseOpponentDisconnected(CreateConnection(OtherMatchId));

        Assert.False(_connection.HasAwayRival);
    }

    [Fact]
    public async Task ReconnectNow_SessionClosed_EndsTheSession()
    {
        bool hasSessionEnded = false;
        _connection.SessionEnded += (_, _) => hasSessionEnded = true;
        _notificationClient.ConnectFailure = new InvalidSessionException();
        _notificationClient.RaiseDisconnected();

        await _connection.ReconnectNow();

        Assert.True(hasSessionEnded);
    }

    [Fact]
    public async Task ReconnectNow_SessionClosed_StopsReconnecting()
    {
        _notificationClient.ConnectFailure = new InvalidSessionException();
        _notificationClient.RaiseDisconnected();

        await _connection.ReconnectNow();

        Assert.False(_connection.IsReconnecting);
    }

    [Fact]
    public async Task SelectSquare_SessionClosed_EndsTheSession()
    {
        _matchClient.MoveFailure = new InvalidSessionException();
        bool hasSessionEnded = false;
        _connection.SessionEnded += (_, _) => hasSessionEnded = true;
        await _matchPlay.SelectSquare(_ownStart);

        await _matchPlay.SelectSquare(_squareAhead);

        Assert.True(hasSessionEnded);
    }

    [Fact]
    public async Task ReconnectNow_ServerDown_KeepsReconnecting()
    {
        _notificationClient.ConnectFailure = new ServerUnreachableException();
        _notificationClient.RaiseDisconnected();

        await _connection.ReconnectNow();

        Assert.True(_connection.IsReconnecting);
    }

    [Fact]
    public void OpponentDisconnected_HalfAMinuteAway_CountsDownTheRest()
    {
        _matchClient.RaiseOpponentDisconnected(CreateConnection(JoinedMatchSampleFactory.MatchId));

        _timeProvider.Advance(_halfMinute);

        Assert.Equal(HalfMinuteLeftText, _connection.CountdownText);
    }

    [Fact]
    public void OpponentDisconnected_HalfAMinuteAway_IsNotEnding()
    {
        _matchClient.RaiseOpponentDisconnected(CreateConnection(JoinedMatchSampleFactory.MatchId));

        _timeProvider.Advance(_halfMinute);

        Assert.False(_connection.IsCountdownEnding);
    }

    [Fact]
    public void OpponentDisconnected_LastSeconds_MarksTheCountdownEnding()
    {
        _matchClient.RaiseOpponentDisconnected(CreateConnection(JoinedMatchSampleFactory.MatchId));

        _timeProvider.Advance(_fiftyFiveSeconds);

        Assert.True(_connection.IsCountdownEnding);
    }

    [Fact]
    public void OpponentReconnected_AwayRival_HidesTheAwayRival()
    {
        _matchClient.RaiseOpponentDisconnected(CreateConnection(JoinedMatchSampleFactory.MatchId));

        _matchClient.RaiseOpponentReconnected(CreateConnection(JoinedMatchSampleFactory.MatchId));

        Assert.False(_connection.HasAwayRival);
    }

    [Fact]
    public void OpponentReconnected_AwayRival_ShowsTheReturn()
    {
        _matchClient.RaiseOpponentDisconnected(CreateConnection(JoinedMatchSampleFactory.MatchId));

        _matchClient.RaiseOpponentReconnected(CreateConnection(JoinedMatchSampleFactory.MatchId));

        Assert.True(_connection.HasSuccessToast);
    }

    [Fact]
    public void Constructor_NobodyAway_StartsWithoutTexts()
    {
        string[] texts = [_connection.OwnAbsenceText, _connection.RivalTitleText, _connection.CountdownText];

        Assert.All(texts, Assert.Empty);
    }

    [Fact]
    public void Constructor_NobodyAway_ShowsNoToast()
    {
        Assert.False(_connection.HasSuccessToast || _connection.HasInformationToast);
    }

    [Fact]
    public void OpponentReconnected_AwayRival_ShowsNoInformationToast()
    {
        _matchClient.RaiseOpponentDisconnected(CreateConnection(JoinedMatchSampleFactory.MatchId));

        _matchClient.RaiseOpponentReconnected(CreateConnection(JoinedMatchSampleFactory.MatchId));

        Assert.False(_connection.HasInformationToast);
    }

    [Fact]
    public async Task ReconnectNow_ServerBack_ShowsNoSuccessToast()
    {
        _matchClient.Rejoined = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch);
        _notificationClient.RaiseDisconnected();

        await _connection.ReconnectNow();

        Assert.False(_connection.HasSuccessToast);
    }

    [Fact]
    public void OpponentReconnected_ThreeSecondsLater_HidesTheToast()
    {
        _matchClient.RaiseOpponentDisconnected(CreateConnection(JoinedMatchSampleFactory.MatchId));
        _matchClient.RaiseOpponentReconnected(CreateConnection(JoinedMatchSampleFactory.MatchId));

        _timeProvider.Advance(_toastDuration);

        Assert.False(_connection.HasSuccessToast);
    }

    [Fact]
    public void OpponentReconnected_NobodyAway_ShowsNoToast()
    {
        _matchClient.RaiseOpponentReconnected(CreateConnection(JoinedMatchSampleFactory.MatchId));

        Assert.False(_connection.HasSuccessToast);
    }

    [Fact]
    public void OpponentReconnected_OtherMatch_KeepsTheCard()
    {
        _matchClient.RaiseOpponentDisconnected(CreateConnection(JoinedMatchSampleFactory.MatchId));

        _matchClient.RaiseOpponentReconnected(CreateConnection(OtherMatchId));

        Assert.True(_connection.HasAwayRival);
    }

    [Fact]
    public void OpponentReconnected_AwayRival_StopsTheCountdown()
    {
        _matchClient.RaiseOpponentDisconnected(CreateConnection(JoinedMatchSampleFactory.MatchId));

        _matchClient.RaiseOpponentReconnected(CreateConnection(JoinedMatchSampleFactory.MatchId));

        Assert.DoesNotContain((_rivalTick, _rivalTick), _timeProvider.ListActiveSchedules());
    }

    [Fact]
    public void OpponentDisconnected_ToldTwice_CountsFromTheFirstTime()
    {
        _matchClient.RaiseOpponentDisconnected(CreateConnection(JoinedMatchSampleFactory.MatchId));
        _timeProvider.Advance(_halfMinute);

        _matchClient.RaiseOpponentDisconnected(CreateConnection(JoinedMatchSampleFactory.MatchId));

        Assert.Equal(_halfMinute, _connection.GetTimeAway(Match.SecondTurnOrder));
    }

    [Fact]
    public void OpponentDisconnected_OwnTurnOrder_ShowsNoCard()
    {
        _matchClient.RaiseOpponentDisconnected(
            CreateConnection(JoinedMatchSampleFactory.MatchId, Match.FirstTurnOrder));

        Assert.False(_connection.HasAwayRival);
    }

    [Fact]
    public void OpponentDisconnected_HalfAMinuteAway_FillsHalfTheBar()
    {
        _matchClient.RaiseOpponentDisconnected(CreateConnection(JoinedMatchSampleFactory.MatchId));

        _timeProvider.Advance(_halfMinute);

        Assert.Equal(HalfTheBar, _connection.RivalProgressPercent);
    }

    [Fact]
    public void OpponentDisconnected_TenSecondsLeft_MarksTheCountdownEnding()
    {
        _matchClient.RaiseOpponentDisconnected(CreateConnection(JoinedMatchSampleFactory.MatchId));

        _timeProvider.Advance(_fiftySeconds);

        Assert.True(_connection.IsCountdownEnding);
    }

    [Fact]
    public void GetTimeAway_RivalPresent_ReturnsZero()
    {
        TimeSpan timeAway = _connection.GetTimeAway(Match.SecondTurnOrder);

        Assert.Equal(TimeSpan.Zero, timeAway);
    }

    [Fact]
    public void GetTimeAway_RivalAway_ReturnsTheTimeSinceTheyLeft()
    {
        _matchClient.RaiseOpponentDisconnected(CreateConnection(JoinedMatchSampleFactory.MatchId));
        _timeProvider.Advance(_halfMinute);

        TimeSpan timeAway = _connection.GetTimeAway(Match.SecondTurnOrder);

        Assert.Equal(_halfMinute, timeAway);
    }

    [Fact]
    public void WasAwayAtEnd_RivalAway_ReturnsTrue()
    {
        _matchClient.RaiseOpponentDisconnected(CreateConnection(JoinedMatchSampleFactory.MatchId));

        bool wasAway = _connection.WasAwayAtEnd(Match.SecondTurnOrder);

        Assert.True(wasAway);
    }

    [Fact]
    public void TrackRejoinedPlayers_RivalAway_ShowsTheAwayRival()
    {
        RejoinedMatch rejoinedMatch = RejoinedMatchSampleFactory.CreateWithRivalConnection(
            _joinedMatch,
            isRivalConnected: false);

        _connection.TrackRejoinedPlayers(rejoinedMatch);

        Assert.True(_connection.HasAwayRival);
    }

    [Fact]
    public void TrackRejoinedPlayers_RivalAlreadyOut_ShowsNoCard()
    {
        RejoinedMatch rejoinedMatch = RejoinedMatchSampleFactory.CreateWithRivalConnection(
            _joinedMatch,
            isRivalConnected: false);
        RejoinedPlayer rivalAlreadyOut = rejoinedMatch.Players[^1] with { HasEnded = true };

        _connection.TrackRejoinedPlayers(rejoinedMatch with { Players = [rivalAlreadyOut] });

        Assert.False(_connection.HasAwayRival);
    }

    [Fact]
    public async Task RefreshMatch_FourPlayersNewsOfAnotherRival_ShowsTheAwayRival()
    {
        MatchConnectionViewModel connection = CreateFourPlayerConnection();
        JoinedMatch fourPlayerMatch = JoinedMatchSampleFactory.CreateFourPlayerWithOwnThirdTurn();
        _fourPlayerMatchClient.Rejoined = RejoinedMatchSampleFactory.CreateWithRivalConnection(
            fourPlayerMatch,
            isRivalConnected: false);
        OpponentConnectionEventArgs newsOfAnotherRival = CreateConnection(JoinedMatchSampleFactory.MatchId);
        _fourPlayerMatchClient.RejoinStarted =
            () => _fourPlayerMatchClient.RaiseOpponentReconnected(newsOfAnotherRival);

        await connection.RefreshMatch();

        Assert.True(connection.IsAway(Match.FirstTurnOrder));
    }

    [Fact]
    public async Task RefreshMatch_FourPlayersRivalLeavesMeanwhile_KeepsTheNews()
    {
        MatchConnectionViewModel connection = CreateFourPlayerConnection();
        JoinedMatch fourPlayerMatch = JoinedMatchSampleFactory.CreateFourPlayerWithOwnThirdTurn();
        _fourPlayerMatchClient.Rejoined = RejoinedMatchSampleFactory.CreateWithRivalConnection(
            fourPlayerMatch,
            isRivalConnected: false);
        ParticipationEndedEventArgs departure = MatchEndSampleFactory.CreateDeparture(
            JoinedMatchSampleFactory.MatchId,
            Match.FirstTurnOrder,
            EndedMatchReason.Disconnection);
        _fourPlayerMatchClient.RejoinStarted = () => _fourPlayerMatchClient.RaiseParticipationEnded(departure);

        await connection.RefreshMatch();

        Assert.False(connection.IsAway(Match.FirstTurnOrder));
    }

    [Theory]
    [InlineData(JoinedMatchSampleFactory.MatchId, Match.SecondTurnOrder, false)]
    [InlineData(OtherMatchId, Match.SecondTurnOrder, true)]
    [InlineData(JoinedMatchSampleFactory.MatchId, Match.FourthTurnOrder, true)]
    public void ParticipationEnded_FourPlayersOneRivalAway_HidesTheCardOnlyWhenThatRivalLeaves(
        int matchId,
        byte departingTurnOrder,
        bool isCardExpected)
    {
        MatchConnectionViewModel connection = CreateFourPlayerConnection();
        _fourPlayerMatchClient.RaiseOpponentDisconnected(CreateConnection(JoinedMatchSampleFactory.MatchId));

        _fourPlayerMatchClient.RaiseParticipationEnded(
            MatchEndSampleFactory.CreateDeparture(matchId, departingTurnOrder, EndedMatchReason.Disconnection));

        Assert.Equal(isCardExpected, connection.HasAwayRival);
    }

    [Fact]
    public void ParticipationEnded_AwayRivalLeaves_IsNoLongerAway()
    {
        MatchConnectionViewModel connection = CreateFourPlayerConnection();
        _fourPlayerMatchClient.RaiseOpponentDisconnected(CreateConnection(JoinedMatchSampleFactory.MatchId));

        _fourPlayerMatchClient.RaiseParticipationEnded(MatchEndSampleFactory.CreateDeparture(
            JoinedMatchSampleFactory.MatchId,
            Match.SecondTurnOrder,
            EndedMatchReason.Disconnection));

        Assert.False(connection.IsAway(Match.SecondTurnOrder));
    }

    [Fact]
    public void ParticipationEnded_TwoRivalsAway_ShowsTheRivalStillAway()
    {
        MatchConnectionViewModel connection = CreateFourPlayerConnection();
        _fourPlayerMatchClient.RaiseOpponentDisconnected(CreateConnection(JoinedMatchSampleFactory.MatchId));
        _timeProvider.Advance(_fiveSeconds);
        _fourPlayerMatchClient.RaiseOpponentDisconnected(
            CreateConnection(JoinedMatchSampleFactory.MatchId, Match.FirstTurnOrder));

        _fourPlayerMatchClient.RaiseParticipationEnded(MatchEndSampleFactory.CreateDeparture(
            JoinedMatchSampleFactory.MatchId,
            Match.SecondTurnOrder,
            EndedMatchReason.Disconnection));

        Assert.Contains(JoinedMatchSampleFactory.RivalNickname, connection.RivalTitleText, StringComparison.Ordinal);
    }

    [Fact]
    public void ParticipationEnded_OwnDepartureWithARivalAway_HidesTheCard()
    {
        MatchConnectionViewModel connection = CreateFourPlayerConnection();
        _fourPlayerMatchClient.RaiseOpponentDisconnected(CreateConnection(JoinedMatchSampleFactory.MatchId));

        _fourPlayerMatchClient.RaiseParticipationEnded(MatchEndSampleFactory.CreateDeparture(
            JoinedMatchSampleFactory.MatchId,
            Match.ThirdTurnOrder,
            EndedMatchReason.Timeout));

        Assert.False(connection.HasAwayRival);
    }

    [Fact]
    public async Task WasAwayAtEnd_BackInTheMatch_ReturnsFalse()
    {
        _matchClient.Rejoined = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch);
        _notificationClient.RaiseDisconnected();
        await _connection.ReconnectNow();

        bool wasAway = _connection.WasAwayAtEnd(Match.FirstTurnOrder);

        Assert.False(wasAway);
    }

    [Fact]
    public void MatchEnded_RivalAway_HidesTheCard()
    {
        _matchClient.RaiseOpponentDisconnected(CreateConnection(JoinedMatchSampleFactory.MatchId));

        EndMatch();

        Assert.False(_connection.HasAwayRival);
    }

    [Fact]
    public void MatchEnded_WhileReconnecting_StopsTheAttempts()
    {
        _notificationClient.RaiseDisconnected();

        EndMatch();

        Assert.False(IsAttemptScheduled());
    }

    [Fact]
    public void Disconnected_MatchOver_LeavesTheResultAlone()
    {
        EndMatch();

        _notificationClient.RaiseDisconnected();

        Assert.False(_connection.IsReconnecting);
    }

    [Fact]
    public void MatchTakenOver_MatchOver_LeavesTheResultAlone()
    {
        EndMatch();

        _matchClient.RaiseMatchTakenOver();

        Assert.False(_connection.IsTakenOver);
    }

    [Fact]
    public void MatchTakenOver_WhileReconnecting_WaitsForTheServerToSayIt()
    {
        _notificationClient.RaiseDisconnected();

        _matchClient.RaiseMatchTakenOver();

        Assert.False(_connection.IsTakenOver);
    }

    [Fact]
    public void Dispose_RivalDisconnectsLater_ShowsNoCard()
    {
        _connection.Dispose();

        _matchClient.RaiseOpponentDisconnected(CreateConnection(JoinedMatchSampleFactory.MatchId));

        Assert.False(_connection.HasAwayRival);
    }

    [Fact]
    public void Dispose_RivalReturnsLater_ShowsNoToast()
    {
        _matchClient.RaiseOpponentDisconnected(CreateConnection(JoinedMatchSampleFactory.MatchId));
        _connection.Dispose();

        _matchClient.RaiseOpponentReconnected(CreateConnection(JoinedMatchSampleFactory.MatchId));

        Assert.False(_connection.HasSuccessToast);
    }

    [Fact]
    public void Dispose_WhileReconnecting_StopsTheAttempts()
    {
        _notificationClient.RaiseDisconnected();

        _connection.Dispose();

        Assert.False(IsAttemptScheduled());
    }

    [Fact]
    public void Dispose_ToastOnScreen_StopsItsTimer()
    {
        _matchClient.RaiseOpponentDisconnected(CreateConnection(JoinedMatchSampleFactory.MatchId));
        _matchClient.RaiseOpponentReconnected(CreateConnection(JoinedMatchSampleFactory.MatchId));

        _connection.Dispose();

        Assert.DoesNotContain((_toastDuration, Timeout.InfiniteTimeSpan), _timeProvider.ListActiveSchedules());
    }

    [Fact]
    public void Dispose_RivalAway_StopsTheCountdown()
    {
        _matchClient.RaiseOpponentDisconnected(CreateConnection(JoinedMatchSampleFactory.MatchId));

        _connection.Dispose();

        Assert.DoesNotContain((_rivalTick, _rivalTick), _timeProvider.ListActiveSchedules());
    }

    [Fact]
    public async Task Dispose_BoardAsksForTheMatchLater_AsksTheServerNothing()
    {
        _connection.Dispose();

        _matchPlay.RequestState();

        await Task.Delay(SettlingMilliseconds, TestContext.Current.CancellationToken);
        Assert.Equal(0, _matchClient.RejoinCount);
    }

    [Fact]
    public void Dispose_Subscribed_RemovesParticipationEndedHandler()
    {
        var connectionMatchClient = new FakeMatchClient();
        Func<MatchConnectionViewModel> createConnection = () => new MatchConnectionViewModel(
            _joinedMatch,
            _matchPlay,
            _notificationClient,
            connectionMatchClient,
            _timeProvider);
        MatchConnectionViewModel connection = InlineUiContext.CreateViewModel(createConnection);

        connection.Dispose();

        bool hasSubscribers = connectionMatchClient.HasParticipationEndedSubscribers();
        Assert.False(hasSubscribers);
    }

    [Fact]
    public void MatchTakenOver_DuringMatch_ShowsTakenOver()
    {
        _matchClient.RaiseMatchTakenOver();

        Assert.True(_connection.IsTakenOver);
    }

    [Fact]
    public async Task MatchTakenOver_RightAfterReconnecting_ShowsTakenOver()
    {
        _matchClient.Rejoined = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch);
        _notificationClient.RaiseDisconnected();
        await _connection.ReconnectNow();

        _matchClient.RaiseMatchTakenOver();

        Assert.True(_connection.IsTakenOver);
    }

    [Fact]
    public void Disconnected_TakenOver_LeavesTheMatchToTheOtherDevice()
    {
        _matchClient.RaiseMatchTakenOver();

        _notificationClient.RaiseDisconnected();

        Assert.False(_connection.IsReconnecting);
    }

    [Fact]
    public void EnsureConnected_ChannelLost_ShowsReconnecting()
    {
        _notificationClient.IsConnected = false;

        _connection.EnsureConnected();

        Assert.True(_connection.IsReconnecting);
    }

    [Fact]
    public void EnsureConnected_Connected_ShowsNothing()
    {
        _notificationClient.IsConnected = true;

        _connection.EnsureConnected();

        Assert.False(_connection.IsReconnecting);
    }

    [Fact]
    public async Task ReconnectNow_ChannelLostWhileRejoining_KeepsReconnecting()
    {
        _matchClient.Rejoined = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch);
        _matchClient.RejoinStarted = _notificationClient.LoseChannelSilently;
        _notificationClient.RaiseDisconnected();

        await _connection.ReconnectNow();

        Assert.True(_connection.IsReconnecting);
    }

    [Fact]
    public void MatchEnded_WhileReconnecting_HidesReconnecting()
    {
        _notificationClient.RaiseDisconnected();
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateRivalAbandonment(Match.FirstTurnOrder);

        _matchClient.RaiseMatchEnded(matchEnd);

        Assert.False(_connection.IsReconnecting);
    }

    [Fact]
    public async Task ReconnectNow_MatchEndsDuringTheFailedAttempt_StopsRetrying()
    {
        _matchClient.RejoinFailure = new ServerUnreachableException();
        _matchClient.RejoinStarted = EndMatch;
        _notificationClient.RaiseDisconnected();

        await _connection.ReconnectNow();

        Assert.Empty(_timeProvider.ListActiveSchedules());
    }

    [Fact]
    public void GoToMenu_TakenOver_AsksForTheMenu()
    {
        bool isMenuRequested = false;
        _connection.ReturnToMenuRequested += (_, _) => isMenuRequested = true;
        _matchClient.RaiseMatchTakenOver();

        _connection.GoToMenu();

        Assert.True(isMenuRequested);
    }

    [Fact]
    public void GoToMenu_TakenOver_ClosesTheNotice()
    {
        _matchClient.RaiseMatchTakenOver();

        _connection.GoToMenu();

        Assert.False(_connection.IsTakenOver);
    }

    [Fact]
    public void GoToMenu_Reconnecting_StopsRetrying()
    {
        _notificationClient.RaiseDisconnected();

        _connection.GoToMenu();

        Assert.False(IsAttemptScheduled());
    }

    private bool IsAttemptScheduled()
    {
        TimeSpan firstDelay = ReconnectionDelays.Find(attemptNumber: 0);
        return _timeProvider.ListActiveSchedules().Contains((firstDelay, Timeout.InfiniteTimeSpan));
    }

    private void EndMatch()
    {
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateRivalAbandonment(Match.FirstTurnOrder);
        _matchClient.RaiseMatchEnded(matchEnd);
    }

    private static OpponentConnectionEventArgs CreateConnection(int matchId)
    {
        return CreateConnection(matchId, Match.SecondTurnOrder);
    }

    private static OpponentConnectionEventArgs CreateConnection(int matchId, byte turnOrder)
    {
        return new OpponentConnectionEventArgs
        {
            MatchId = matchId,
            TurnOrder = turnOrder,
        };
    }

    private MatchConnectionViewModel CreateFourPlayerConnection()
    {
        JoinedMatch fourPlayerMatch = JoinedMatchSampleFactory.CreateFourPlayerWithOwnThirdTurn();
        Func<MatchPlayViewModel> createMatchPlay = () => new MatchPlayViewModel(
            fourPlayerMatch,
            _fourPlayerMatchClient,
            _timeProvider);
        MatchPlayViewModel matchPlay = InlineUiContext.CreateViewModel(createMatchPlay);
        Func<MatchConnectionViewModel> createConnection = () => new MatchConnectionViewModel(
            fourPlayerMatch,
            matchPlay,
            _notificationClient,
            _fourPlayerMatchClient,
            _timeProvider);
        MatchConnectionViewModel connection = InlineUiContext.CreateViewModel(createConnection);
        _fourPlayerViewModels.Add(connection);
        _fourPlayerViewModels.Add(matchPlay);
        return connection;
    }
}
