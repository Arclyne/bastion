using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Matches.Connection;
using Bastion.Client.Networking.Notifications.Matches;
using Bastion.Client.Screens.Matches;
using Bastion.Client.Screens.Matches.Connection;
using Bastion.Client.Tests.Fakes;
using Bastion.Domain.Matches;
using Xunit;

namespace Bastion.Client.Tests.Screens.Matches;

public sealed class TestMatchConnectionCatchUp : IDisposable
{
    private const string HalfMinuteLeftText = "0:30";
    private const int OneQuestion = 1;
    private const int TwoQuestions = 2;
    private const int SettlingMilliseconds = 50;
    private const int PatienceSeconds = 5;

    private static readonly DateTimeOffset _startedAt = new(2027, 1, 2, 18, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan _firstRetryDelay = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan _secondRetryDelay = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan _halfAbsence = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan _almostOverdue = TimeSpan.FromSeconds(64);
    private static readonly TimeSpan _overdue = TimeSpan.FromSeconds(65);
    private static readonly TimeSpan _oneSecond = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan _fiveSeconds = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(PatienceSeconds);

    private readonly FakeMatchClient _matchClient = new();
    private readonly FakeNotificationClient _notificationClient = new()
    {
        IsConnected = true,
    };

    private readonly ManualTimeProvider _timeProvider = new(_startedAt);
    private readonly TaskCompletionSource _serverAnswer = new();
    private readonly JoinedMatch _joinedMatch = JoinedMatchSampleFactory.CreateWithOwnTurnOrder(Match.FirstTurnOrder);
    private readonly MatchPlayViewModel _matchPlay;
    private readonly MatchConnectionViewModel _connection;
    private bool _isAnotherAttemptScheduled;

    public TestMatchConnectionCatchUp()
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
        _serverAnswer.TrySetResult();
        _connection.Dispose();
        _matchPlay.Dispose();
    }

    [Fact]
    public void Disconnected_FirstAttempt_IsScheduledInASecond()
    {
        _notificationClient.RaiseDisconnected();

        Assert.Contains((_firstRetryDelay, Timeout.InfiniteTimeSpan), _timeProvider.ListActiveSchedules());
    }

    [Fact]
    public async Task Disconnected_FirstAttemptDue_AsksForTheMatch()
    {
        _matchClient.Rejoined = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch);
        _notificationClient.RaiseDisconnected();

        _timeProvider.Advance(_firstRetryDelay);

        await WaitForQuestionsAsync(OneQuestion);
        Assert.False(_connection.IsReconnecting);
    }

    [Fact]
    public async Task ReconnectNow_Fails_WaitsLongerForTheNextAttempt()
    {
        await FailAfterAsync(TimeSpan.Zero);

        Assert.Contains((_secondRetryDelay, Timeout.InfiniteTimeSpan), _timeProvider.ListActiveSchedules());
    }

    [Fact]
    public async Task Disconnected_AgainAfterSeveralAttempts_StartsWithTheShortestWait()
    {
        await FailAfterAsync(TimeSpan.Zero);
        _notificationClient.ConnectFailure = null;
        _matchClient.Rejoined = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch);
        await _connection.ReconnectNow();

        _notificationClient.RaiseDisconnected();

        Assert.Contains((_firstRetryDelay, Timeout.InfiniteTimeSpan), _timeProvider.ListActiveSchedules());
    }

    [Fact]
    public async Task ReconnectNow_AnswerOnItsWay_KeepsNoOtherAttemptScheduled()
    {
        _isAnotherAttemptScheduled = true;
        _matchClient.Rejoined = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch);
        _matchClient.RejoinStarted = RecordScheduledAttempt;
        _notificationClient.RaiseDisconnected();

        await _connection.ReconnectNow();

        Assert.False(_isAnotherAttemptScheduled);
    }

    [Fact]
    public async Task Disconnected_ToldTwice_CountsFromTheFirstTime()
    {
        _notificationClient.ConnectFailure = new ServerUnreachableException();
        _notificationClient.RaiseDisconnected();
        _timeProvider.CorrectClock(_halfAbsence);
        _notificationClient.RaiseDisconnected();
        _timeProvider.CorrectClock(_halfAbsence);

        await _connection.ReconnectNow();

        Assert.True(_connection.CanLeaveForMenu);
    }

    [Fact]
    public async Task Dispose_AnswerOnItsWay_LeavesTheBoardAlone()
    {
        _matchClient.Rejoined = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch);
        _matchClient.RejoinStarted = _connection.Dispose;
        _notificationClient.RaiseDisconnected();

        await _connection.ReconnectNow();

        Assert.True(_matchPlay.IsOffline);
    }

    [Fact]
    public void Disconnected_OwnTurn_SaysTheClockKeepsRunning()
    {
        _notificationClient.RaiseDisconnected();

        Assert.Equal(Strings.LostConnectionClock, _connection.OwnAbsenceText);
    }

    [Fact]
    public async Task Disconnected_RivalTurn_SaysTheMatchGoesOn()
    {
        RejoinedMatch answer = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch);
        _matchClient.Rejoined = answer with { CurrentTurnOrder = Match.SecondTurnOrder };
        await _connection.RefreshMatch();

        _notificationClient.RaiseDisconnected();

        Assert.Equal(Strings.LostConnectionMatchOn, _connection.OwnAbsenceText);
    }

    [Theory]
    [InlineData(59, false)]
    [InlineData(60, true)]
    public async Task ReconnectNow_FailsAfterSeconds_OffersTheMenuOnceTheMinuteIsOver(
        int secondsAway,
        bool isMenuExpected)
    {
        await FailAfterAsync(TimeSpan.FromSeconds(secondsAway));

        Assert.Equal(isMenuExpected, _connection.CanLeaveForMenu);
    }

    [Fact]
    public async Task ReconnectNow_FailsAfterAMinute_SaysTheMatchMayBeOver()
    {
        await FailAfterAsync(MatchConnectionPolicy.ReturnDelay);

        Assert.Equal(Strings.LostConnectionMaybeOver, _connection.OwnAbsenceText);
    }

    [Fact]
    public async Task Disconnected_AgainAfterALongAbsence_StartsOver()
    {
        await FailAfterAsync(MatchConnectionPolicy.ReturnDelay);
        _notificationClient.ConnectFailure = null;
        _matchClient.Rejoined = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch);
        await _connection.ReconnectNow();

        _notificationClient.RaiseDisconnected();

        Assert.False(_connection.CanLeaveForMenu);
    }

    [Fact]
    public async Task CatchUpOnEntry_RivalCameBackMeanwhile_HidesTheCard()
    {
        EnterWithRivalAway();
        _matchClient.Rejoined = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch);

        await _connection.CatchUpOnEntry();

        Assert.False(_connection.HasAwayRival);
    }

    [Fact]
    public async Task CatchUpOnEntry_RivalMovedMeanwhile_ShowsTheNewestBoard()
    {
        _matchClient.Rejoined = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch);

        await _connection.CatchUpOnEntry();

        Assert.Equal(RejoinedMatchSampleFactory.NextMoveNumberAfterTwoMoves, _matchPlay.NextMoveNumber);
    }

    [Fact]
    public async Task CatchUpOnEntry_ChannelLost_ShowsReconnecting()
    {
        _notificationClient.LoseChannelSilently();

        await _connection.CatchUpOnEntry();

        Assert.True(_connection.IsReconnecting);
    }

    [Fact]
    public async Task CatchUpOnEntry_MatchOver_AsksNothing()
    {
        _matchPlay.ApplyRejoinedMatch(RejoinedMatchSampleFactory.CreateEndedByRivalClaim(_joinedMatch));

        await _connection.CatchUpOnEntry();

        Assert.Equal(0, _matchClient.RejoinCount);
    }

    [Fact]
    public async Task RefreshMatch_AnyMatch_LeavesAnotherChosenDeviceAlone()
    {
        _matchClient.Rejoined = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch);

        await _connection.RefreshMatch();

        Assert.Equal(OneQuestion, _matchClient.ResumeCount);
    }

    [Fact]
    public async Task ReconnectNow_AnyMatch_LeavesAnotherChosenDeviceAlone()
    {
        _matchClient.Rejoined = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch);
        _notificationClient.RaiseDisconnected();

        await _connection.ReconnectNow();

        Assert.Equal(OneQuestion, _matchClient.ResumeCount);
    }

    [Fact]
    public async Task RefreshMatch_PlayedElsewhere_SaysSo()
    {
        AnswerPlayedElsewhere();

        await _connection.RefreshMatch();

        Assert.True(_connection.IsTakenOver);
    }

    [Fact]
    public async Task RefreshMatch_PlayedElsewhere_TakesTheBoardOffline()
    {
        AnswerPlayedElsewhere();

        await _connection.RefreshMatch();

        Assert.True(_matchPlay.IsOffline);
    }

    [Fact]
    public async Task ReconnectNow_PlayedElsewhere_SaysSoInsteadOfReconnecting()
    {
        AnswerPlayedElsewhere();
        _notificationClient.RaiseDisconnected();

        await _connection.ReconnectNow();

        Assert.Equal((true, false), (_connection.IsTakenOver, _connection.IsReconnecting));
    }

    [Fact]
    public async Task ReconnectNow_PlayedElsewhere_KeepsTheBoardOffline()
    {
        AnswerPlayedElsewhere();
        _notificationClient.RaiseDisconnected();

        await _connection.ReconnectNow();

        Assert.True(_matchPlay.IsOffline);
    }

    [Fact]
    public void RivalAway_WaitJustOver_AsksNothingYet()
    {
        _matchClient.RaiseOpponentDisconnected(CreateRivalConnection());

        _timeProvider.Advance(_almostOverdue);

        Assert.Equal(0, _matchClient.RejoinCount);
    }

    [Fact]
    public async Task RivalAway_NoOutcomeAfterTheWait_ShowsTheWaitOfTheServer()
    {
        _matchClient.Rejoined = RejoinedMatchSampleFactory.CreateWithRivalConnection(
            _joinedMatch,
            isRivalConnected: false);
        _matchClient.RaiseOpponentDisconnected(CreateRivalConnection());

        _timeProvider.Advance(_overdue);
        await WaitForQuestionsAsync(OneQuestion);

        Assert.Equal(HalfMinuteLeftText, _connection.CountdownText);
    }

    [Fact]
    public async Task RivalAway_StillNoOutcome_AsksAgainFiveSecondsLater()
    {
        StayOverdue();
        _timeProvider.Advance(_overdue);
        await WaitForQuestionsAsync(OneQuestion);

        _timeProvider.Advance(_fiveSeconds);

        await WaitForQuestionsAsync(TwoQuestions);
        Assert.Equal(TwoQuestions, _matchClient.RejoinCount);
    }

    [Fact]
    public async Task RivalAway_JustAsked_WaitsBeforeAskingAgain()
    {
        StayOverdue();
        _timeProvider.Advance(_overdue);
        await WaitForQuestionsAsync(OneQuestion);

        _timeProvider.Advance(_oneSecond);

        await Task.Delay(SettlingMilliseconds, TestContext.Current.CancellationToken);
        Assert.Equal(OneQuestion, _matchClient.RejoinCount);
    }

    [Fact]
    public async Task RivalAway_AnswerOnItsWay_AsksNoOtherMeanwhile()
    {
        StayOverdue();
        _matchClient.RejoinStarted = WaitForTheServer;
        _timeProvider.Advance(_overdue);
        await WaitForQuestionsAsync(OneQuestion);

        _timeProvider.Advance(_fiveSeconds);

        await Task.Delay(SettlingMilliseconds, TestContext.Current.CancellationToken);
        Assert.Equal(OneQuestion, _matchClient.RejoinCount);
    }

    [Fact]
    public async Task RivalAway_ServerCannotAnswer_KeepsTheBoard()
    {
        StayOverdue();
        _matchClient.RejoinFailure = new ServerErrorException();

        _timeProvider.Advance(_overdue);

        await WaitForQuestionsAsync(OneQuestion);
        Assert.False(_connection.IsReconnecting);
    }

    [Fact]
    public async Task RivalAway_ServerOutOfReach_ShowsReconnecting()
    {
        StayOverdue();
        _matchClient.RejoinFailure = new ServerUnreachableException();

        _timeProvider.Advance(_overdue);

        await WaitForQuestionsAsync(OneQuestion);
        Assert.True(_connection.IsReconnecting);
    }

    [Fact]
    public async Task RivalAway_OwnConnectionLost_LeavesTheQuestionToTheReconnection()
    {
        _notificationClient.ConnectFailure = new ServerUnreachableException();
        _matchClient.RaiseOpponentDisconnected(CreateRivalConnection());
        _notificationClient.RaiseDisconnected();

        _timeProvider.Advance(_overdue);

        await Task.Delay(SettlingMilliseconds, TestContext.Current.CancellationToken);
        Assert.Equal(0, _matchClient.RejoinCount);
    }

    [Fact]
    public async Task RivalAway_PlayingOnAnotherDevice_AsksNothing()
    {
        _matchClient.RaiseOpponentDisconnected(CreateRivalConnection());
        _matchClient.RaiseMatchTakenOver();

        _timeProvider.Advance(_overdue);

        await Task.Delay(SettlingMilliseconds, TestContext.Current.CancellationToken);
        Assert.Equal(0, _matchClient.RejoinCount);
    }

    [Fact]
    public async Task RefreshMatch_OlderAnswerArrivesLast_KeepsTheNewestState()
    {
        RejoinedMatch olderAnswer = RejoinedMatchSampleFactory.CreateWithRivalConnection(
            _joinedMatch,
            isRivalConnected: false);
        _matchClient.RejoinStarted = () => AnswerANewerQuestionFirst(olderAnswer);

        await _connection.RefreshMatch();

        Assert.False(_connection.HasAwayRival);
    }

    private static OpponentConnectionEventArgs CreateRivalConnection()
    {
        return new OpponentConnectionEventArgs
        {
            MatchId = JoinedMatchSampleFactory.MatchId,
            TurnOrder = Match.SecondTurnOrder,
        };
    }

    private async Task FailAfterAsync(TimeSpan timeAway)
    {
        _notificationClient.ConnectFailure = new ServerUnreachableException();
        _notificationClient.RaiseDisconnected();
        _timeProvider.CorrectClock(timeAway);
        await _connection.ReconnectNow();
    }

    private void RecordScheduledAttempt()
    {
        _isAnotherAttemptScheduled = _timeProvider.ListActiveSchedules()
            .Contains((_firstRetryDelay, Timeout.InfiniteTimeSpan));
    }

    private void AnswerPlayedElsewhere()
    {
        RejoinedMatch answer = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch);
        _matchClient.Rejoined = answer with { IsPlayedElsewhere = true };
    }

    private void EnterWithRivalAway()
    {
        RejoinedMatch answerOnEntry = RejoinedMatchSampleFactory.CreateWithRivalConnection(
            _joinedMatch,
            isRivalConnected: false);
        _connection.TrackRejoinedPlayers(answerOnEntry);
        _matchPlay.ApplyRejoinedMatch(answerOnEntry);
    }

    private void AnswerANewerQuestionFirst(RejoinedMatch olderAnswer)
    {
        _matchClient.RejoinStarted = null;
        _matchClient.Rejoined = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch);
        _connection.RefreshMatch().Wait(_patience);
        _matchClient.Rejoined = olderAnswer;
    }

    private void WaitForTheServer()
    {
        _serverAnswer.Task.Wait(_patience);
    }

    private void StayOverdue()
    {
        RejoinedMatch answer = RejoinedMatchSampleFactory.CreateWithRivalConnection(
            _joinedMatch,
            isRivalConnected: false);
        RejoinedPlayer overdueRival = answer.Players[^1] with { TimeAway = _overdue };
        _matchClient.Rejoined = answer with { Players = [answer.Players[0], overdueRival] };
        _matchClient.RaiseOpponentDisconnected(CreateRivalConnection());
    }

    private async Task WaitForQuestionsAsync(int questionCount)
    {
        using var patience = new CancellationTokenSource(_patience);
        while (_matchClient.RejoinCount < questionCount)
        {
            await Task.Delay(1, patience.Token);
        }

        await Task.Delay(SettlingMilliseconds, TestContext.Current.CancellationToken);
    }
}
