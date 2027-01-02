using System;
using System.Collections.Generic;
using System.ServiceModel;
using System.Threading;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Notifications;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Tests.Fakes;
using Bastion.Contracts.Notifications;
using Bastion.Contracts.Notifications.Chat;
using Bastion.Contracts.Notifications.Friends;
using Bastion.Contracts.Notifications.Matches;
using Bastion.Contracts.Notifications.Matchmaking;
using Bastion.Contracts.Notifications.Rooms;
using Bastion.Contracts.Rooms;
using Bastion.Contracts.Sessions;
using Xunit;
using TimerSchedule = (System.TimeSpan DueTime, System.TimeSpan Period);

namespace Bastion.Client.Tests.Notifications;

public sealed class TestNotificationClient : IDisposable
{
    private const string SessionToken = "4f1c9a7e-session";
    private const int LaterConnectionWaitSeconds = 10;

    private static readonly DateTimeOffset _startedAt = new(2026, 12, 9, 18, 0, 0, TimeSpan.Zero);
    private static readonly DateTime _sentAt = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan _laterConnectionWait = TimeSpan.FromSeconds(LaterConnectionWaitSeconds);

    private readonly NotificationCallback _notificationCallback = new();
    private readonly FakeSessionChannelFactory _channelFactory = new();
    private readonly ManualTimeProvider _timeProvider = new(_startedAt);
    private readonly FakeSessionChannel _laterChannel = new();
    private readonly Thread _laterConnection;
    private readonly NotificationClient _notificationClient;
    private EventArgs? _receivedEventArgs;
    private IReadOnlyList<TimerSchedule> _schedulesDuringKeepAlive = [];
    private int _rememberedConnectionNumber;
    private bool _hasOverlapped;

    public TestNotificationClient()
    {
        _notificationClient = new NotificationClient(_notificationCallback, _channelFactory, _timeProvider);
        _laterConnection = new Thread(ConnectAgain) { IsBackground = true };
    }

    public void Dispose()
    {
        _notificationClient.Dispose();
    }

    [Fact]
    public void Connect_NullSessionToken_ThrowsArgumentNull()
    {
        Action connect = () => _notificationClient.Connect(null!);

        Assert.Throws<ArgumentNullException>("sessionToken", connect);
    }

    [Fact]
    public void Connect_AnyToken_SubscribesWithTheToken()
    {
        _notificationClient.Connect(SessionToken);

        Assert.Equal(SessionToken, _channelFactory.Channel.ReceivedSessionToken);
    }

    [Fact]
    public void Connect_Subscribed_SchedulesTheKeepAlive()
    {
        TimerSchedule[] expectedSchedules = [(ConnectionSignal.Interval, Timeout.InfiniteTimeSpan)];

        _notificationClient.Connect(SessionToken);

        Assert.Equal(expectedSchedules, _timeProvider.ListActiveSchedules());
    }

    [Fact]
    public void Connect_KeepAliveDue_SendsKeepAlive()
    {
        _notificationClient.Connect(SessionToken);

        _timeProvider.Advance(ConnectionSignal.Interval);

        Assert.True(_channelFactory.Channel.HasReceivedKeepAlive);
    }

    [Fact]
    public void Connect_KeepAliveAnswered_SchedulesTheNextOne()
    {
        TimerSchedule[] expectedSchedules = [(ConnectionSignal.Interval, Timeout.InfiniteTimeSpan)];
        _notificationClient.Connect(SessionToken);

        _timeProvider.Advance(ConnectionSignal.Interval);

        Assert.Equal(expectedSchedules, _timeProvider.ListActiveSchedules());
    }

    [Fact]
    public void Connect_KeepAliveUnanswered_SendsNoOtherMeanwhile()
    {
        _schedulesDuringKeepAlive = [(ConnectionSignal.Interval, Timeout.InfiniteTimeSpan)];
        _channelFactory.Channel.DuringKeepAlive = RecordActiveSchedules;
        _notificationClient.Connect(SessionToken);

        _timeProvider.Advance(ConnectionSignal.Interval);

        Assert.Empty(_schedulesDuringKeepAlive);
    }

    [Fact]
    public void Disconnect_DuringTheKeepAlive_SchedulesNoOther()
    {
        _channelFactory.Channel.DuringKeepAlive = _notificationClient.Disconnect;
        _notificationClient.Connect(SessionToken);

        _timeProvider.Advance(ConnectionSignal.Interval);

        Assert.Empty(_timeProvider.ListActiveSchedules());
    }

    [Fact]
    public void RequestReconnection_DuringTheKeepAlive_SchedulesNoOther()
    {
        _channelFactory.Channel.DuringKeepAlive = LoseConnection;
        _notificationClient.Connect(SessionToken);

        _timeProvider.Advance(ConnectionSignal.Interval);

        Assert.Empty(_timeProvider.ListActiveSchedules());
    }

    [Fact]
    public void Connect_LostConnection_ThrowsConnectionLost()
    {
        _channelFactory.Channel.Failure = new CommunicationException();
        Action connect = () => _notificationClient.Connect(SessionToken);

        Assert.Throws<ConnectionLostException>(connect);
    }

    [Fact]
    public void Connect_TimedOut_ThrowsConnectionLost()
    {
        _channelFactory.Channel.Failure = new TimeoutException();
        Action connect = () => _notificationClient.Connect(SessionToken);

        Assert.Throws<ConnectionLostException>(connect);
    }

    [Fact]
    public void Connect_InvalidSession_ThrowsInvalidSession()
    {
        _channelFactory.Channel.Failure = new FaultException<InvalidSessionFault>(new InvalidSessionFault());
        Action connect = () => _notificationClient.Connect(SessionToken);

        Assert.Throws<InvalidSessionException>(connect);
    }

    [Fact]
    public void Connect_LostConnection_AbortsTheChannel()
    {
        _channelFactory.Channel.Failure = new CommunicationException();
        Action connect = () => _notificationClient.Connect(SessionToken);

        _ = Record.Exception(connect);

        Assert.True(_channelFactory.Channel.IsAborted);
    }

    [Fact]
    public void Connect_TimedOut_AbortsTheChannel()
    {
        _channelFactory.Channel.Failure = new TimeoutException();
        Action connect = () => _notificationClient.Connect(SessionToken);

        _ = Record.Exception(connect);

        Assert.True(_channelFactory.Channel.IsAborted);
    }

    [Fact]
    public void Connect_LostConnection_SchedulesNoKeepAlive()
    {
        _channelFactory.Channel.Failure = new CommunicationException();
        Action connect = () => _notificationClient.Connect(SessionToken);

        _ = Record.Exception(connect);

        Assert.Empty(_timeProvider.ListActiveSchedules());
    }

    [Fact]
    public void Connect_AlreadyConnected_ClosesThePreviousChannel()
    {
        FakeSessionChannel previousChannel = _channelFactory.Channel;
        _notificationClient.Connect(SessionToken);
        _channelFactory.Channel = new FakeSessionChannel();

        _notificationClient.Connect(SessionToken);

        Assert.True(previousChannel.IsClosed);
    }

    [Fact]
    public void Disconnect_Connected_ClosesTheChannel()
    {
        _notificationClient.Connect(SessionToken);

        _notificationClient.Disconnect();

        Assert.True(_channelFactory.Channel.IsClosed);
    }

    [Fact]
    public void Disconnect_Connected_StopsKeepAlive()
    {
        _notificationClient.Connect(SessionToken);

        _notificationClient.Disconnect();

        Assert.Empty(_timeProvider.ListActiveSchedules());
    }

    [Fact]
    public void Disconnect_FaultedChannel_AbortsTheChannel()
    {
        _notificationClient.Connect(SessionToken);
        _channelFactory.Channel.State = CommunicationState.Faulted;

        _notificationClient.Disconnect();

        Assert.True(_channelFactory.Channel.IsAborted);
    }

    [Fact]
    public void Disconnect_LostConnectionWhileClosing_AbortsTheChannel()
    {
        _notificationClient.Connect(SessionToken);
        _channelFactory.Channel.CloseFailure = new CommunicationException();

        _notificationClient.Disconnect();

        Assert.True(_channelFactory.Channel.IsAborted);
    }

    [Fact]
    public void Disconnect_TimedOutWhileClosing_AbortsTheChannel()
    {
        _notificationClient.Connect(SessionToken);
        _channelFactory.Channel.CloseFailure = new TimeoutException();

        _notificationClient.Disconnect();

        Assert.True(_channelFactory.Channel.IsAborted);
    }

    [Fact]
    public void Disconnect_Twice_LeavesTheChannelClosed()
    {
        _notificationClient.Connect(SessionToken);
        _notificationClient.Disconnect();

        _notificationClient.Disconnect();

        Assert.False(_channelFactory.Channel.IsAborted);
    }

    [Fact]
    public void Disconnect_NotConnected_DoesNotThrow()
    {
        Action disconnect = _notificationClient.Disconnect;

        Exception? exception = Record.Exception(disconnect);

        Assert.Null(exception);
    }

    [Fact]
    public void Abort_Connected_AbortsTheChannel()
    {
        _notificationClient.Connect(SessionToken);

        _notificationClient.Abort();

        Assert.True(_channelFactory.Channel.IsAborted);
    }

    [Fact]
    public void Abort_Connected_DoesNotCloseTheChannel()
    {
        _notificationClient.Connect(SessionToken);

        _notificationClient.Abort();

        Assert.False(_channelFactory.Channel.IsClosed);
    }

    [Fact]
    public void Abort_Connected_StopsKeepAlive()
    {
        _notificationClient.Connect(SessionToken);

        _notificationClient.Abort();

        Assert.Empty(_timeProvider.ListActiveSchedules());
    }

    [Fact]
    public void Abort_Connected_DoesNotAnnounceDisconnection()
    {
        _notificationClient.Connect(SessionToken);
        _notificationClient.Disconnected += RecordEvent;

        _notificationClient.Abort();

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void Abort_WhileConnecting_LeavesTheClientDisconnected()
    {
        _channelFactory.Channel.DuringSubscribe = _notificationClient.Abort;

        _notificationClient.Connect(SessionToken);

        Assert.False(_notificationClient.IsConnected);
    }

    [Fact]
    public void Abort_WhileConnecting_ReleasesTheNewChannel()
    {
        _channelFactory.Channel.DuringSubscribe = _notificationClient.Abort;

        _notificationClient.Connect(SessionToken);

        Assert.True(_channelFactory.Channel.IsClosed || _channelFactory.Channel.IsAborted);
    }

    [Fact]
    public void Abort_NotConnected_DoesNotThrow()
    {
        Action abort = _notificationClient.Abort;

        Exception? exception = Record.Exception(abort);

        Assert.Null(exception);
    }

    [Fact]
    public void Dispose_Connected_ClosesTheChannel()
    {
        _notificationClient.Connect(SessionToken);

        _notificationClient.Dispose();

        Assert.True(_channelFactory.Channel.IsClosed);
    }

    [Fact]
    public void Dispose_AnyState_DisposesTheKeepAliveTimer()
    {
        _notificationClient.Dispose();

        Assert.False(_timeProvider.HasUndisposedTimers());
    }

    [Fact]
    public void Disconnected_ChannelFaulted_RaisesDisconnected()
    {
        _notificationClient.Disconnected += RecordEvent;
        _notificationClient.Connect(SessionToken);

        _channelFactory.Channel.RaiseFaulted();

        Assert.Same(EventArgs.Empty, _receivedEventArgs);
    }

    [Fact]
    public void Disconnected_ChannelFaulted_StopsKeepAlive()
    {
        _notificationClient.Connect(SessionToken);

        _channelFactory.Channel.RaiseFaulted();

        Assert.Empty(_timeProvider.ListActiveSchedules());
    }

    [Fact]
    public void Disconnected_ChannelClosedByServer_RaisesDisconnected()
    {
        _notificationClient.Disconnected += RecordEvent;
        _notificationClient.Connect(SessionToken);

        _channelFactory.Channel.RaiseClosed();

        Assert.Same(EventArgs.Empty, _receivedEventArgs);
    }

    [Fact]
    public void Disconnected_ChannelClosedByServer_StopsKeepAlive()
    {
        _notificationClient.Connect(SessionToken);

        _channelFactory.Channel.RaiseClosed();

        Assert.Empty(_timeProvider.ListActiveSchedules());
    }

    [Fact]
    public void Disconnected_ClosedByDisconnect_DoesNotRaiseDisconnected()
    {
        _notificationClient.Disconnected += RecordEvent;
        _notificationClient.Connect(SessionToken);

        _notificationClient.Disconnect();

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void Disconnected_FaultDuringSubscribe_DoesNotRaiseDisconnected()
    {
        _notificationClient.Disconnected += RecordEvent;
        _channelFactory.Channel.DuringSubscribe = _channelFactory.Channel.RaiseFaulted;
        _channelFactory.Channel.Failure = new CommunicationException();
        Action connect = () => _notificationClient.Connect(SessionToken);

        Assert.Throws<ConnectionLostException>(connect);

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void Connect_DisconnectedWhileSubscribing_ClosesTheNewChannel()
    {
        _channelFactory.Channel.DuringSubscribe = _notificationClient.Disconnect;

        _notificationClient.Connect(SessionToken);

        Assert.True(_channelFactory.Channel.IsClosed);
    }

    [Fact]
    public void Connect_DisconnectedWhileSubscribing_SchedulesNoKeepAlive()
    {
        _channelFactory.Channel.DuringSubscribe = _notificationClient.Disconnect;

        _notificationClient.Connect(SessionToken);

        Assert.Empty(_timeProvider.ListActiveSchedules());
    }

    [Fact]
    public void Connect_AnotherConnectionInProgress_WaitsForItToFinish()
    {
        _channelFactory.Channel.DuringSubscribe = StartLaterConnection;

        ConnectUntilBothFinish();

        Assert.False(_hasOverlapped);
    }

    [Fact]
    public void Connect_AnotherConnectionInProgress_KeepsTheLatestChannel()
    {
        FakeSessionChannel earlierChannel = _channelFactory.Channel;
        earlierChannel.DuringSubscribe = StartLaterConnection;

        ConnectUntilBothFinish();

        Assert.Equal((true, false), (earlierChannel.IsClosed, _laterChannel.IsClosed));
    }

    [Fact]
    public void Connect_AnotherConnectionInProgress_LeavesTheClientConnected()
    {
        _channelFactory.Channel.DuringSubscribe = StartLaterConnection;

        ConnectUntilBothFinish();

        Assert.True(_notificationClient.IsConnected);
    }

    [Fact]
    public void Connect_AnotherConnectionStuck_DoesNotWaitForItToFinish()
    {
        _channelFactory.Channel.DuringSubscribe = StayStuckUntilTheLaterConnectionEnds;

        ConnectUntilBothFinish();

        Assert.True(_hasOverlapped);
    }

    [Fact]
    public void Connect_DisconnectedWhileWaiting_DoesNotSubscribe()
    {
        _channelFactory.Channel.DuringSubscribe = StartLaterConnectionAndDisconnect;

        ConnectUntilBothFinish();

        Assert.Null(_laterChannel.ReceivedSessionToken);
    }

    [Fact]
    public void Disconnected_FaultAfterDisconnect_IgnoresTheFault()
    {
        _notificationClient.Disconnected += RecordEvent;
        _notificationClient.Connect(SessionToken);
        _notificationClient.Disconnect();

        _channelFactory.Channel.RaiseFaulted();

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void Disconnected_KeepAliveLostConnection_RaisesDisconnected()
    {
        _notificationClient.Disconnected += RecordEvent;
        _channelFactory.Channel.KeepAliveFailure = new CommunicationException();
        _notificationClient.Connect(SessionToken);

        _timeProvider.Advance(ConnectionSignal.Interval);

        Assert.Same(EventArgs.Empty, _receivedEventArgs);
    }

    [Fact]
    public void Disconnected_KeepAliveTimedOut_RaisesDisconnected()
    {
        _notificationClient.Disconnected += RecordEvent;
        _channelFactory.Channel.KeepAliveFailure = new TimeoutException();
        _notificationClient.Connect(SessionToken);

        _timeProvider.Advance(ConnectionSignal.Interval);

        Assert.Same(EventArgs.Empty, _receivedEventArgs);
    }

    [Fact]
    public void Disconnected_KeepAliveFailed_StopsKeepAlive()
    {
        _channelFactory.Channel.KeepAliveFailure = new CommunicationException();
        _notificationClient.Connect(SessionToken);

        _timeProvider.Advance(ConnectionSignal.Interval);

        Assert.Empty(_timeProvider.ListActiveSchedules());
    }

    [Fact]
    public void Disconnected_ChannelClosedDuringKeepAlive_IgnoresTheFailure()
    {
        _notificationClient.Disconnected += RecordEvent;
        _channelFactory.Channel.KeepAliveFailure = new ObjectDisposedException(nameof(FakeSessionChannel));
        _notificationClient.Connect(SessionToken);

        _timeProvider.Advance(ConnectionSignal.Interval);

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void RequestReconnection_Connected_RaisesDisconnected()
    {
        _notificationClient.Connect(SessionToken);
        _notificationClient.Disconnected += RecordEvent;

        _notificationClient.RequestReconnection(_notificationClient.ConnectionNumber);

        Assert.Same(EventArgs.Empty, _receivedEventArgs);
    }

    [Fact]
    public void RequestReconnection_NeverConnected_RaisesNothing()
    {
        _notificationClient.Disconnected += RecordEvent;

        _notificationClient.RequestReconnection(_notificationClient.ConnectionNumber);

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void RequestReconnection_AlreadyRequested_RaisesNothing()
    {
        _notificationClient.Connect(SessionToken);
        int connectionNumber = _notificationClient.ConnectionNumber;
        _notificationClient.RequestReconnection(connectionNumber);
        _notificationClient.Disconnected += RecordEvent;

        _notificationClient.RequestReconnection(connectionNumber);

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void RequestReconnection_PreviousConnection_KeepsTheNewChannel()
    {
        _notificationClient.Connect(SessionToken);
        int previousConnectionNumber = _notificationClient.ConnectionNumber;
        _channelFactory.Channel = new FakeSessionChannel();
        _notificationClient.Connect(SessionToken);

        _notificationClient.RequestReconnection(previousConnectionNumber);

        Assert.True(_notificationClient.IsConnected);
    }

    [Fact]
    public void RequestReconnection_CallStartedBeforeConnecting_KeepsTheNewChannel()
    {
        int connectionNumberBeforeConnecting = _notificationClient.ConnectionNumber;
        _notificationClient.Connect(SessionToken);

        _notificationClient.RequestReconnection(connectionNumberBeforeConnecting);

        Assert.True(_notificationClient.IsConnected);
    }

    [Fact]
    public void RequestReconnection_CallStartedWhileConnecting_KeepsTheNewChannel()
    {
        _channelFactory.Channel.DuringSubscribe = RememberConnectionNumber;
        _notificationClient.Connect(SessionToken);

        _notificationClient.RequestReconnection(_rememberedConnectionNumber);

        Assert.True(_notificationClient.IsConnected);
    }

    [Fact]
    public void RequestReconnection_Connected_AbortsTheChannel()
    {
        _notificationClient.Connect(SessionToken);

        _notificationClient.RequestReconnection(_notificationClient.ConnectionNumber);

        Assert.True(_channelFactory.Channel.IsAborted);
    }

    [Fact]
    public void RequestReconnection_Connected_StopsKeepAlive()
    {
        _notificationClient.Connect(SessionToken);

        _notificationClient.RequestReconnection(_notificationClient.ConnectionNumber);

        Assert.Empty(_timeProvider.ListActiveSchedules());
    }

    [Fact]
    public void RequestReconnection_Connected_LeavesTheClientDisconnected()
    {
        _notificationClient.Connect(SessionToken);

        _notificationClient.RequestReconnection(_notificationClient.ConnectionNumber);

        Assert.False(_notificationClient.IsConnected);
    }

    [Fact]
    public void ConnectionNumber_ConnectedAgain_Changes()
    {
        _notificationClient.Connect(SessionToken);
        int previousConnectionNumber = _notificationClient.ConnectionNumber;
        _channelFactory.Channel = new FakeSessionChannel();

        _notificationClient.Connect(SessionToken);

        Assert.NotEqual(previousConnectionNumber, _notificationClient.ConnectionNumber);
    }

    [Fact]
    public void IsConnected_NeverConnected_ReturnsFalse()
    {
        Assert.False(_notificationClient.IsConnected);
    }

    [Fact]
    public void IsConnected_Subscribed_ReturnsTrue()
    {
        _notificationClient.Connect(SessionToken);

        Assert.True(_notificationClient.IsConnected);
    }

    [Fact]
    public void IsConnected_ChannelLost_ReturnsFalse()
    {
        _notificationClient.Connect(SessionToken);

        _channelFactory.Channel.RaiseFaulted();

        Assert.False(_notificationClient.IsConnected);
    }

    [Fact]
    public void Disconnected_FaultAfterKeepAliveFailure_IgnoresTheFault()
    {
        _channelFactory.Channel.KeepAliveFailure = new CommunicationException();
        _notificationClient.Connect(SessionToken);
        _timeProvider.Advance(ConnectionSignal.Interval);
        _notificationClient.Disconnected += RecordEvent;

        _channelFactory.Channel.RaiseFaulted();

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void Disconnected_PreviousChannelFaulted_IgnoresTheFault()
    {
        FakeSessionChannel previousChannel = _channelFactory.Channel;
        _notificationClient.Connect(SessionToken);
        _channelFactory.Channel = new FakeSessionChannel();
        _notificationClient.Connect(SessionToken);
        _notificationClient.Disconnected += RecordEvent;

        previousChannel.RaiseFaulted();

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void Disconnected_Unsubscribed_IgnoresTheFault()
    {
        _notificationClient.Disconnected += RecordEvent;
        _notificationClient.Disconnected -= RecordEvent;
        _notificationClient.Connect(SessionToken);

        _channelFactory.Channel.RaiseFaulted();

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void ChatMessagePosted_Subscribed_ReceivesTheNotification()
    {
        _notificationClient.ChatMessagePosted += RecordEvent;
        var notification = new ChatMessageNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.NotNull(_receivedEventArgs);
    }

    [Fact]
    public void ChatMessagePosted_Unsubscribed_IgnoresTheNotification()
    {
        _notificationClient.ChatMessagePosted += RecordEvent;
        _notificationClient.ChatMessagePosted -= RecordEvent;
        var notification = new ChatMessageNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void MatchChatMessagePosted_Subscribed_ReceivesTheNotification()
    {
        _notificationClient.MatchChatMessagePosted += RecordEvent;
        var notification = new MatchChatMessageNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.NotNull(_receivedEventArgs);
    }

    [Fact]
    public void MatchChatMessagePosted_Unsubscribed_IgnoresTheNotification()
    {
        _notificationClient.MatchChatMessagePosted += RecordEvent;
        _notificationClient.MatchChatMessagePosted -= RecordEvent;
        var notification = new MatchChatMessageNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void ParticipationEnded_Subscribed_ReceivesTheNotification()
    {
        _notificationClient.ParticipationEnded += RecordEvent;
        var notification = new ParticipationEndedNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.NotNull(_receivedEventArgs);
    }

    [Fact]
    public void ParticipationEnded_Unsubscribed_IgnoresTheNotification()
    {
        _notificationClient.ParticipationEnded += RecordEvent;
        _notificationClient.ParticipationEnded -= RecordEvent;
        var notification = new ParticipationEndedNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void MatchEnded_Subscribed_ReceivesTheNotification()
    {
        _notificationClient.MatchEnded += RecordEvent;
        var notification = new MatchEndedNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.NotNull(_receivedEventArgs);
    }

    [Fact]
    public void MatchEnded_Unsubscribed_IgnoresTheNotification()
    {
        _notificationClient.MatchEnded += RecordEvent;
        _notificationClient.MatchEnded -= RecordEvent;
        var notification = new MatchEndedNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void PawnMoved_Subscribed_ReceivesTheNotification()
    {
        _notificationClient.PawnMoved += RecordEvent;
        var notification = new PawnMovedNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.NotNull(_receivedEventArgs);
    }

    [Fact]
    public void PawnMoved_Unsubscribed_IgnoresTheNotification()
    {
        _notificationClient.PawnMoved += RecordEvent;
        _notificationClient.PawnMoved -= RecordEvent;
        var notification = new PawnMovedNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void WallPlaced_Subscribed_ReceivesTheNotification()
    {
        _notificationClient.WallPlaced += RecordEvent;
        var notification = new WallPlacedNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.NotNull(_receivedEventArgs);
    }

    [Fact]
    public void WallPlaced_Unsubscribed_IgnoresTheNotification()
    {
        _notificationClient.WallPlaced += RecordEvent;
        _notificationClient.WallPlaced -= RecordEvent;
        var notification = new WallPlacedNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void OpponentDisconnected_Subscribed_ReceivesTheNotification()
    {
        _notificationClient.OpponentDisconnected += RecordEvent;
        var notification = new OpponentDisconnectedNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.NotNull(_receivedEventArgs);
    }

    [Fact]
    public void OpponentDisconnected_Unsubscribed_IgnoresTheNotification()
    {
        _notificationClient.OpponentDisconnected += RecordEvent;
        _notificationClient.OpponentDisconnected -= RecordEvent;
        var notification = new OpponentDisconnectedNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void OpponentReconnected_Subscribed_ReceivesTheNotification()
    {
        _notificationClient.OpponentReconnected += RecordEvent;
        var notification = new OpponentReconnectedNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.NotNull(_receivedEventArgs);
    }

    [Fact]
    public void OpponentReconnected_Unsubscribed_IgnoresTheNotification()
    {
        _notificationClient.OpponentReconnected += RecordEvent;
        _notificationClient.OpponentReconnected -= RecordEvent;
        var notification = new OpponentReconnectedNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void MatchTakenOver_Subscribed_ReceivesTheNotification()
    {
        _notificationClient.MatchTakenOver += RecordEvent;
        var notification = new MatchTakenOverNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.NotNull(_receivedEventArgs);
    }

    [Fact]
    public void MatchTakenOver_Unsubscribed_IgnoresTheNotification()
    {
        _notificationClient.MatchTakenOver += RecordEvent;
        _notificationClient.MatchTakenOver -= RecordEvent;
        var notification = new MatchTakenOverNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void DrawOffered_Subscribed_ReceivesTheNotification()
    {
        _notificationClient.DrawOffered += RecordEvent;
        var notification = new DrawOfferedNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.NotNull(_receivedEventArgs);
    }

    [Fact]
    public void DrawOffered_Unsubscribed_IgnoresTheNotification()
    {
        _notificationClient.DrawOffered += RecordEvent;
        _notificationClient.DrawOffered -= RecordEvent;
        var notification = new DrawOfferedNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void DrawRejected_Subscribed_ReceivesTheNotification()
    {
        _notificationClient.DrawRejected += RecordEvent;
        var notification = new DrawRejectedNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.NotNull(_receivedEventArgs);
    }

    [Fact]
    public void DrawRejected_Unsubscribed_IgnoresTheNotification()
    {
        _notificationClient.DrawRejected += RecordEvent;
        _notificationClient.DrawRejected -= RecordEvent;
        var notification = new DrawRejectedNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void DrawOfferExpired_Subscribed_ReceivesTheNotification()
    {
        _notificationClient.DrawOfferExpired += RecordEvent;
        var notification = new DrawOfferExpiredNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.NotNull(_receivedEventArgs);
    }

    [Fact]
    public void DrawOfferExpired_Unsubscribed_IgnoresTheNotification()
    {
        _notificationClient.DrawOfferExpired += RecordEvent;
        _notificationClient.DrawOfferExpired -= RecordEvent;
        var notification = new DrawOfferExpiredNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void SanctionApplied_Subscribed_ReceivesTheNotification()
    {
        _notificationClient.SanctionApplied += RecordEvent;
        var notification = new SanctionAppliedNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.NotNull(_receivedEventArgs);
    }

    [Fact]
    public void SanctionApplied_Unsubscribed_IgnoresTheNotification()
    {
        _notificationClient.SanctionApplied += RecordEvent;
        _notificationClient.SanctionApplied -= RecordEvent;
        var notification = new SanctionAppliedNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void MatchFound_Subscribed_ReceivesTheNotification()
    {
        _notificationClient.MatchFound += RecordEvent;
        var notification = new MatchFoundNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.NotNull(_receivedEventArgs);
    }

    [Fact]
    public void MatchFound_Unsubscribed_IgnoresTheNotification()
    {
        _notificationClient.MatchFound += RecordEvent;
        _notificationClient.MatchFound -= RecordEvent;
        var notification = new MatchFoundNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void PresenceRequested_Subscribed_ReceivesTheNotification()
    {
        _notificationClient.PresenceRequested += RecordEvent;
        var notification = new PresenceRequestedNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.NotNull(_receivedEventArgs);
    }

    [Fact]
    public void PresenceRequested_Unsubscribed_IgnoresTheNotification()
    {
        _notificationClient.PresenceRequested += RecordEvent;
        _notificationClient.PresenceRequested -= RecordEvent;
        var notification = new PresenceRequestedNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void SearchEnded_Subscribed_ReceivesTheNotification()
    {
        _notificationClient.SearchEnded += RecordEvent;
        var notification = new SearchEndedNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.NotNull(_receivedEventArgs);
    }

    [Fact]
    public void SearchEnded_Unsubscribed_IgnoresTheNotification()
    {
        _notificationClient.SearchEnded += RecordEvent;
        _notificationClient.SearchEnded -= RecordEvent;
        var notification = new SearchEndedNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void FriendPresenceChanged_Subscribed_ReceivesTheNotification()
    {
        _notificationClient.FriendPresenceChanged += RecordEvent;
        var notification = new FriendPresenceNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.NotNull(_receivedEventArgs);
    }

    [Fact]
    public void FriendPresenceChanged_Unsubscribed_IgnoresTheNotification()
    {
        _notificationClient.FriendPresenceChanged += RecordEvent;
        _notificationClient.FriendPresenceChanged -= RecordEvent;
        var notification = new FriendPresenceNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void FriendshipRequested_Subscribed_ReceivesTheNotification()
    {
        _notificationClient.FriendshipRequested += RecordEvent;
        var notification = new FriendRequestNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.NotNull(_receivedEventArgs);
    }

    [Fact]
    public void FriendshipRequested_Unsubscribed_IgnoresTheNotification()
    {
        _notificationClient.FriendshipRequested += RecordEvent;
        _notificationClient.FriendshipRequested -= RecordEvent;
        var notification = new FriendRequestNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void FriendshipStarted_Subscribed_ReceivesTheNotification()
    {
        _notificationClient.FriendshipStarted += RecordEvent;
        var notification = new FriendshipStartedNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.NotNull(_receivedEventArgs);
    }

    [Fact]
    public void FriendshipStarted_Unsubscribed_IgnoresTheNotification()
    {
        _notificationClient.FriendshipStarted += RecordEvent;
        _notificationClient.FriendshipStarted -= RecordEvent;
        var notification = new FriendshipStartedNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void PrivateMessagePosted_Subscribed_ReceivesTheNotification()
    {
        _notificationClient.PrivateMessagePosted += RecordEvent;
        var notification = new PrivateMessageNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.NotNull(_receivedEventArgs);
    }

    [Fact]
    public void PrivateMessagePosted_Unsubscribed_IgnoresTheNotification()
    {
        _notificationClient.PrivateMessagePosted += RecordEvent;
        _notificationClient.PrivateMessagePosted -= RecordEvent;
        var notification = new PrivateMessageNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void RoomUpdated_Subscribed_ReceivesTheNotification()
    {
        _notificationClient.RoomUpdated += RecordEvent;
        var notification = new RoomUpdatedNotification { Room = new RoomState(), OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.NotNull(_receivedEventArgs);
    }

    [Fact]
    public void RoomUpdated_Unsubscribed_IgnoresTheNotification()
    {
        _notificationClient.RoomUpdated += RecordEvent;
        _notificationClient.RoomUpdated -= RecordEvent;
        var notification = new RoomUpdatedNotification { Room = new RoomState(), OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void RoomClosed_Subscribed_ReceivesTheNotification()
    {
        _notificationClient.RoomClosed += RecordEvent;
        var notification = new RoomClosedNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.NotNull(_receivedEventArgs);
    }

    [Fact]
    public void RoomClosed_Unsubscribed_IgnoresTheNotification()
    {
        _notificationClient.RoomClosed += RecordEvent;
        _notificationClient.RoomClosed -= RecordEvent;
        var notification = new RoomClosedNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void RoomInvitationStarted_Subscribed_ReceivesTheNotification()
    {
        _notificationClient.RoomInvitationStarted += RecordEvent;
        var notification = new RoomInvitationNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.NotNull(_receivedEventArgs);
    }

    [Fact]
    public void RoomInvitationStarted_Unsubscribed_IgnoresTheNotification()
    {
        _notificationClient.RoomInvitationStarted += RecordEvent;
        _notificationClient.RoomInvitationStarted -= RecordEvent;
        var notification = new RoomInvitationNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void RoomInvitationEnded_Subscribed_ReceivesTheNotification()
    {
        _notificationClient.RoomInvitationEnded += RecordEvent;
        var notification = new RoomInvitationEndedNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.NotNull(_receivedEventArgs);
    }

    [Fact]
    public void RoomInvitationEnded_Unsubscribed_IgnoresTheNotification()
    {
        _notificationClient.RoomInvitationEnded += RecordEvent;
        _notificationClient.RoomInvitationEnded -= RecordEvent;
        var notification = new RoomInvitationEndedNotification { OccurredAt = _sentAt };

        _notificationCallback.Notify(notification);

        Assert.Null(_receivedEventArgs);
    }

    private void ConnectUntilBothFinish()
    {
        _notificationClient.Connect(SessionToken);
        bool isFinished = _laterConnection.Join(_laterConnectionWait);
        if (!isFinished)
        {
            throw new TimeoutException("The later connection did not finish.");
        }
    }

    private void ConnectAgain()
    {
        _notificationClient.Connect(SessionToken);
    }

    private void StartLaterConnection()
    {
        _channelFactory.Channel = _laterChannel;
        _laterConnection.Start();
        SpinWait.SpinUntil(IsLaterConnectionSettled, _laterConnectionWait);
        _hasOverlapped = _laterChannel.ReceivedSessionToken is not null;
    }

    private bool IsLaterConnectionSettled()
    {
        bool isWaiting = _laterConnection.ThreadState.HasFlag(ThreadState.WaitSleepJoin);
        return isWaiting || !_laterConnection.IsAlive;
    }

    private void StayStuckUntilTheLaterConnectionEnds()
    {
        _channelFactory.Channel = _laterChannel;
        _laterConnection.Start();
        _laterConnection.Join(_laterConnectionWait);
        _hasOverlapped = _laterChannel.ReceivedSessionToken is not null;
    }

    private void StartLaterConnectionAndDisconnect()
    {
        StartLaterConnection();
        _notificationClient.Disconnect();
    }

    private void LoseConnection()
    {
        _notificationClient.RequestReconnection(_notificationClient.ConnectionNumber);
    }

    private void RememberConnectionNumber()
    {
        _rememberedConnectionNumber = _notificationClient.ConnectionNumber;
    }

    private void RecordActiveSchedules()
    {
        _schedulesDuringKeepAlive = _timeProvider.ListActiveSchedules();
    }

    private void RecordEvent(object? sender, EventArgs e)
    {
        _receivedEventArgs = e;
    }
}
