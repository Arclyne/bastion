using System;
using System.Threading.Tasks;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Matches;
using Bastion.Client.Networking.Notifications.Matches;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens.Matches;
using Bastion.Client.Screens.Matches.Connection;
using Bastion.Client.Tests.Fakes;
using Bastion.Domain.Matches;
using Bastion.Domain.Matches.Boards;
using Xunit;

namespace Bastion.Client.Tests.Screens.Matches;

public sealed class TestMatchRefresh : IDisposable
{
    private const int CenterColumnIndex = 4;
    private const int FirstRowIndex = 0;
    private const int DirectRequest = 1;

    private static readonly BoardCoordinates _ownStart = new(CenterColumnIndex, FirstRowIndex);
    private static readonly BoardCoordinates _forward = new(CenterColumnIndex, FirstRowIndex + 1);
    private static readonly DateTimeOffset _startedAt = new(2026, 11, 19, 18, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(5);

    private static readonly TimeSpan _moveNotificationWait = TimeSpan.FromSeconds(
        MatchPlayViewModel.MoveNotificationWaitSeconds);

    private readonly FakeMatchClient _matchClient = new();
    private readonly FakeNotificationClient _notificationClient = new();
    private readonly ManualTimeProvider _timeProvider = new(_startedAt);
    private readonly JoinedMatch _joinedMatch = JoinedMatchSampleFactory.CreateWithOwnTurnOrder(Match.FirstTurnOrder);
    private readonly TaskCompletionSource _settled = new();
    private readonly MatchPlayViewModel _matchPlay;
    private readonly MatchConnectionViewModel _connection;

    public TestMatchRefresh()
    {
        _matchClient.Rejoined = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch);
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

    public static TheoryData<Exception> RefreshFailures =>
    [
        new ServerErrorException(),
        new ServerUnreachableException(),
        new ConnectionLostException(),
    ];

    public void Dispose()
    {
        _connection.Dispose();
        _matchPlay.Dispose();
    }

    [Fact]
    public async Task StateRequested_DoubtfulMove_RebuildsTheBoard()
    {
        _matchPlay.StateChanged += SettleWhenRebuilt;
        _matchClient.MoveFailure = new ServerErrorException();

        await SendOwnMove();

        await _settled.Task.WaitAsync(_patience);
        Assert.Equal(RejoinedMatchSampleFactory.NextMoveNumberAfterTwoMoves, _matchPlay.NextMoveNumber);
    }

    [Fact]
    public async Task StateRequested_AfterDispose_AsksNothing()
    {
        _connection.Dispose();
        _matchClient.MoveFailure = new ServerErrorException();
        await SendOwnMove();

        await _connection.RefreshMatch();

        Assert.Equal(DirectRequest, _matchClient.RejoinCount);
    }

    [Fact]
    public async Task ConnectionDoubted_OwnMoveNeverCameBack_StartsReconnecting()
    {
        _notificationClient.ConnectFailure = new ServerUnreachableException();

        await LoseOwnMove();

        Assert.True(_connection.IsReconnecting);
    }

    [Fact]
    public async Task ReconnectNow_OwnMoveNeverCameBack_RebuildsTheBoard()
    {
        _matchPlay.StateChanged += SettleWhenRebuilt;
        await LoseOwnMove();

        await _connection.ReconnectNow();

        await _settled.Task.WaitAsync(_patience);
        Assert.Equal(RejoinedMatchSampleFactory.NextMoveNumberAfterTwoMoves, _matchPlay.NextMoveNumber);
    }

    [Theory]
    [MemberData(nameof(RefreshFailures))]
    public async Task RefreshMatch_ServerFails_StartsReconnecting(Exception failure)
    {
        _matchClient.RejoinFailure = failure;

        await _connection.RefreshMatch();

        Assert.True(_connection.IsReconnecting);
    }

    [Fact]
    public async Task RefreshMatch_ServerAnswers_KeepsTheNotificationChannel()
    {
        await _connection.RefreshMatch();

        Assert.Equal(0, _notificationClient.ConnectCount);
    }

    [Fact]
    public async Task RefreshMatch_ServerAnswers_SaysNothing()
    {
        await _connection.RefreshMatch();

        Assert.False(_connection.HasToast);
    }

    [Fact]
    public async Task RefreshMatch_RivalWentAway_ShowsTheAwayRival()
    {
        _matchClient.Rejoined = RejoinedMatchSampleFactory.CreateWithRivalConnection(
            _joinedMatch,
            isRivalConnected: false);

        await _connection.RefreshMatch();

        Assert.True(_connection.HasAwayRival);
    }

    [Fact]
    public async Task RefreshMatch_RivalCameBackMeanwhile_KeepsTheNews()
    {
        TakeTheRivalAway();
        _matchClient.RejoinStarted = BringTheRivalBack;
        _matchClient.Rejoined = RejoinedMatchSampleFactory.CreateWithRivalConnection(
            _joinedMatch,
            isRivalConnected: false);

        await _connection.RefreshMatch();

        Assert.False(_connection.HasAwayRival);
    }

    [Fact]
    public async Task RefreshMatch_RivalLeftMeanwhile_KeepsTheNews()
    {
        _matchClient.RejoinStarted = TakeTheRivalAway;

        await _connection.RefreshMatch();

        Assert.True(_connection.HasAwayRival);
    }

    [Fact]
    public async Task RefreshMatch_RivalLeftBefore_BelievesTheServer()
    {
        TakeTheRivalAway();

        await _connection.RefreshMatch();

        Assert.False(_connection.HasAwayRival);
    }

    [Fact]
    public async Task ReconnectNow_RivalCameBackMeanwhile_KeepsTheNews()
    {
        _notificationClient.RaiseDisconnected();
        _matchClient.RejoinStarted = BringTheRivalBack;
        _matchClient.Rejoined = RejoinedMatchSampleFactory.CreateWithRivalConnection(
            _joinedMatch,
            isRivalConnected: false);

        await _connection.ReconnectNow();

        Assert.False(_connection.HasAwayRival);
    }

    [Fact]
    public async Task ReconnectNow_RivalLeftMeanwhile_KeepsTheNews()
    {
        _notificationClient.RaiseDisconnected();
        _matchClient.RejoinStarted = TakeTheRivalAway;

        await _connection.ReconnectNow();

        Assert.True(_connection.HasAwayRival);
    }

    [Fact]
    public async Task ReconnectNow_RivalCameBackBefore_BelievesTheServer()
    {
        BringTheRivalBack();
        _notificationClient.RaiseDisconnected();
        _matchClient.Rejoined = RejoinedMatchSampleFactory.CreateWithRivalConnection(
            _joinedMatch,
            isRivalConnected: false);

        await _connection.ReconnectNow();

        Assert.True(_connection.HasAwayRival);
    }

    [Fact]
    public async Task RefreshMatch_MatchHadEnded_ShowsTheEnd()
    {
        _matchClient.Rejoined = RejoinedMatchSampleFactory.CreateEndedByRivalClaim(_joinedMatch);

        await _connection.RefreshMatch();

        Assert.True(_matchPlay.IsMatchOver);
    }

    [Fact]
    public async Task RefreshMatch_SessionClosed_EndsTheSession()
    {
        bool hasSessionEnded = false;
        _connection.SessionEnded += (_, _) => hasSessionEnded = true;
        _matchClient.RejoinFailure = new InvalidSessionException();

        await _connection.RefreshMatch();

        Assert.True(hasSessionEnded);
    }

    [Fact]
    public async Task RefreshMatch_NeverPlayedTheMatch_GoesToTheMenu()
    {
        bool isMenuRequested = false;
        _connection.ReturnToMenuRequested += (_, _) => isMenuRequested = true;
        _matchClient.RejoinFailure = new MatchNotJoinedException();

        await _connection.RefreshMatch();

        Assert.True(isMenuRequested);
    }

    [Fact]
    public async Task RefreshMatch_ConnectionDropsMeanwhile_KeepsTheBoardOffline()
    {
        _matchClient.RejoinStarted = _notificationClient.RaiseDisconnected;

        await _connection.RefreshMatch();

        Assert.True(_matchPlay.IsOffline);
    }

    [Fact]
    public async Task RefreshMatch_TakenOverMeanwhile_KeepsTheBoardOffline()
    {
        _matchClient.RejoinStarted = _matchClient.RaiseMatchTakenOver;

        await _connection.RefreshMatch();

        Assert.True(_matchPlay.IsOffline);
    }

    [Fact]
    public async Task RefreshMatch_MatchEndsMeanwhile_KeepsTheLastBoard()
    {
        _matchClient.RejoinStarted = EndMatch;

        await _connection.RefreshMatch();

        Assert.Equal(Match.FirstMoveNumber, _matchPlay.NextMoveNumber);
    }

    [Fact]
    public async Task Dispose_SessionEndsLater_TellsNobody()
    {
        bool hasSessionEnded = false;
        _connection.SessionEnded += (_, _) => hasSessionEnded = true;
        _connection.Dispose();
        _matchClient.MoveFailure = new InvalidSessionException();

        await SendOwnMove();

        Assert.False(hasSessionEnded);
    }

    private async Task LoseOwnMove()
    {
        await SendOwnMove();
        _timeProvider.Advance(_moveNotificationWait);
    }

    private async Task SendOwnMove()
    {
        await _matchPlay.SelectSquare(_ownStart);
        await _matchPlay.SelectSquare(_forward);
    }

    private void SettleWhenRebuilt(object? sender, EventArgs e)
    {
        if (_matchPlay.NextMoveNumber == RejoinedMatchSampleFactory.NextMoveNumberAfterTwoMoves)
        {
            _settled.TrySetResult();
        }
    }

    private void TakeTheRivalAway()
    {
        _matchClient.RaiseOpponentDisconnected(CreateRivalConnection());
    }

    private void BringTheRivalBack()
    {
        _matchClient.RaiseOpponentReconnected(CreateRivalConnection());
    }

    private static OpponentConnectionEventArgs CreateRivalConnection()
    {
        return new OpponentConnectionEventArgs
        {
            MatchId = JoinedMatchSampleFactory.MatchId,
            TurnOrder = Match.SecondTurnOrder,
        };
    }

    private void EndMatch()
    {
        _matchClient.RaiseMatchEnded(MatchEndSampleFactory.CreateRivalAbandonment(Match.FirstTurnOrder));
    }
}
