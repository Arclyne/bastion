using System;
using System.ServiceModel;
using System.Threading;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Notifications.Chat;
using Bastion.Client.Networking.Notifications.Friends;
using Bastion.Client.Networking.Notifications.Matches;
using Bastion.Client.Networking.Notifications.Matchmaking;
using Bastion.Client.Networking.Notifications.Rooms;
using Bastion.Contracts.Sessions;
using log4net;

namespace Bastion.Client.Networking.Notifications;

public sealed class NotificationClient : INotificationClient, IReconnectionRequester, IDisposable
{
    private const int ConnectionTurnWaitSeconds = 3;
    private const int NoConnection = 0;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(NotificationClient));
    private static readonly TimeSpan _connectionTurnWait = TimeSpan.FromSeconds(ConnectionTurnWaitSeconds);

    private readonly NotificationCallback _notificationCallback;
    private readonly ISessionChannelFactory _sessionChannelFactory;
    private readonly ITimer _keepAliveTimer;
    private readonly Lock _connectionLock = new();
    private readonly Lock _channelLock = new();
    private ISessionService? _sessionChannel;
    private int _connectionNumber;
    private bool _isKeepingAlive;

    public NotificationClient(
        NotificationCallback notificationCallback,
        ISessionChannelFactory sessionChannelFactory,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(notificationCallback);
        ArgumentNullException.ThrowIfNull(sessionChannelFactory);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _notificationCallback = notificationCallback;
        _sessionChannelFactory = sessionChannelFactory;
        _keepAliveTimer = timeProvider.CreateTimer(SendKeepAlive, state: null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    public bool IsConnected => Volatile.Read(ref _isKeepingAlive);

    public int ConnectionNumber
    {
        get
        {
            lock (_channelLock)
            {
                int connectionNumber = IsConnected ? _connectionNumber : NoConnection;
                return connectionNumber;
            }
        }
    }

    public event EventHandler<ChatMessagePostedEventArgs>? ChatMessagePosted
    {
        add => _notificationCallback.ChatMessagePosted += value;
        remove => _notificationCallback.ChatMessagePosted -= value;
    }

    public event EventHandler<MatchChatMessagePostedEventArgs>? MatchChatMessagePosted
    {
        add => _notificationCallback.MatchChatMessagePosted += value;
        remove => _notificationCallback.MatchChatMessagePosted -= value;
    }

    public event EventHandler<ParticipationEndedEventArgs>? ParticipationEnded
    {
        add => _notificationCallback.ParticipationEnded += value;
        remove => _notificationCallback.ParticipationEnded -= value;
    }

    public event EventHandler<MatchEndedEventArgs>? MatchEnded
    {
        add => _notificationCallback.MatchEnded += value;
        remove => _notificationCallback.MatchEnded -= value;
    }

    public event EventHandler<PawnMovedEventArgs>? PawnMoved
    {
        add => _notificationCallback.PawnMoved += value;
        remove => _notificationCallback.PawnMoved -= value;
    }

    public event EventHandler<WallPlacedEventArgs>? WallPlaced
    {
        add => _notificationCallback.WallPlaced += value;
        remove => _notificationCallback.WallPlaced -= value;
    }

    public event EventHandler<OpponentConnectionEventArgs>? OpponentDisconnected
    {
        add => _notificationCallback.OpponentDisconnected += value;
        remove => _notificationCallback.OpponentDisconnected -= value;
    }

    public event EventHandler<OpponentConnectionEventArgs>? OpponentReconnected
    {
        add => _notificationCallback.OpponentReconnected += value;
        remove => _notificationCallback.OpponentReconnected -= value;
    }

    public event EventHandler? MatchTakenOver
    {
        add => _notificationCallback.MatchTakenOver += value;
        remove => _notificationCallback.MatchTakenOver -= value;
    }

    public event EventHandler<DrawEventArgs>? DrawOffered
    {
        add => _notificationCallback.DrawOffered += value;
        remove => _notificationCallback.DrawOffered -= value;
    }

    public event EventHandler<DrawEventArgs>? DrawRejected
    {
        add => _notificationCallback.DrawRejected += value;
        remove => _notificationCallback.DrawRejected -= value;
    }

    public event EventHandler<DrawEventArgs>? DrawOfferExpired
    {
        add => _notificationCallback.DrawOfferExpired += value;
        remove => _notificationCallback.DrawOfferExpired -= value;
    }

    public event EventHandler<SanctionAppliedEventArgs>? SanctionApplied
    {
        add => _notificationCallback.SanctionApplied += value;
        remove => _notificationCallback.SanctionApplied -= value;
    }

    public event EventHandler<MatchFoundEventArgs>? MatchFound
    {
        add => _notificationCallback.MatchFound += value;
        remove => _notificationCallback.MatchFound -= value;
    }

    public event EventHandler<PresenceRequestedEventArgs>? PresenceRequested
    {
        add => _notificationCallback.PresenceRequested += value;
        remove => _notificationCallback.PresenceRequested -= value;
    }

    public event EventHandler<SearchEndedEventArgs>? SearchEnded
    {
        add => _notificationCallback.SearchEnded += value;
        remove => _notificationCallback.SearchEnded -= value;
    }

    public event EventHandler<FriendPresenceChangedEventArgs>? FriendPresenceChanged
    {
        add => _notificationCallback.FriendPresenceChanged += value;
        remove => _notificationCallback.FriendPresenceChanged -= value;
    }

    public event EventHandler<FriendshipRequestedEventArgs>? FriendshipRequested
    {
        add => _notificationCallback.FriendshipRequested += value;
        remove => _notificationCallback.FriendshipRequested -= value;
    }

    public event EventHandler<FriendshipStartedEventArgs>? FriendshipStarted
    {
        add => _notificationCallback.FriendshipStarted += value;
        remove => _notificationCallback.FriendshipStarted -= value;
    }

    public event EventHandler<PrivateMessagePostedEventArgs>? PrivateMessagePosted
    {
        add => _notificationCallback.PrivateMessagePosted += value;
        remove => _notificationCallback.PrivateMessagePosted -= value;
    }

    public event EventHandler<RoomUpdatedEventArgs>? RoomUpdated
    {
        add => _notificationCallback.RoomUpdated += value;
        remove => _notificationCallback.RoomUpdated -= value;
    }

    public event EventHandler<RoomClosedEventArgs>? RoomClosed
    {
        add => _notificationCallback.RoomClosed += value;
        remove => _notificationCallback.RoomClosed -= value;
    }

    public event EventHandler<RoomInvitationStartedEventArgs>? RoomInvitationStarted
    {
        add => _notificationCallback.RoomInvitationStarted += value;
        remove => _notificationCallback.RoomInvitationStarted -= value;
    }

    public event EventHandler<RoomInvitationEndedEventArgs>? RoomInvitationEnded
    {
        add => _notificationCallback.RoomInvitationEnded += value;
        remove => _notificationCallback.RoomInvitationEnded -= value;
    }

    public event EventHandler? Disconnected;

    public void Connect(string sessionToken)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        int connectionNumber = ReleaseCurrentChannel();
        bool hasTurn = _connectionLock.TryEnter(_connectionTurnWait);
        try
        {
            OpenLatestChannel(sessionToken, connectionNumber);
        }
        finally
        {
            if (hasTurn)
            {
                _connectionLock.Exit();
            }
        }
    }

    public void Disconnect()
    {
        ReleaseCurrentChannel();
    }

    public void Abort()
    {
        lock (_channelLock)
        {
            _connectionNumber++;
        }

        TryStopKeepAlive();
        AbortCurrentChannel();
    }

    public void RequestReconnection(int connectionNumber)
    {
        if (connectionNumber == NoConnection || connectionNumber != ConnectionNumber)
        {
            return;
        }

        _logger.Warn("A call to the server failed; the notification channel has to be connected again.");
        AbortCurrentChannel();
        OnDisconnected();
    }

    public void Dispose()
    {
        Disconnect();
        _keepAliveTimer.Dispose();
    }

    private bool IsLatestConnection(int connectionNumber)
    {
        lock (_channelLock)
        {
            return connectionNumber == _connectionNumber;
        }
    }

    private void OpenLatestChannel(string sessionToken, int connectionNumber)
    {
        if (!IsLatestConnection(connectionNumber))
        {
            _logger.Info("A connection to the notification channel was skipped; a newer request replaced it.");
            return;
        }

        OpenChannel(sessionToken, connectionNumber);
    }

    private void OpenChannel(string sessionToken, int connectionNumber)
    {
        ISessionService channel = _sessionChannelFactory.CreateChannel();
        var communicationObject = (ICommunicationObject)channel;
        communicationObject.Faulted += HandleChannelLost;
        communicationObject.Closed += HandleChannelLost;
        try
        {
            channel.Subscribe(sessionToken);
        }
        catch (CommunicationException ex)
        {
            throw AbortAndTranslate(communicationObject, ex);
        }
        catch (TimeoutException ex)
        {
            throw AbortAndTranslate(communicationObject, ex);
        }

        bool isKept = TryKeepChannel(channel, connectionNumber);
        if (!isKept)
        {
            Release(communicationObject);
        }
    }

    private void AbortCurrentChannel()
    {
        ISessionService? channel;
        lock (_channelLock)
        {
            channel = _sessionChannel;
            _sessionChannel = null;
        }

        if (channel is null)
        {
            return;
        }

        var communicationObject = (ICommunicationObject)channel;
        StopWatching(communicationObject);
        communicationObject.Abort();
    }

    private bool TryStopKeepAlive()
    {
        bool wasKeepingAlive = Interlocked.Exchange(ref _isKeepingAlive, false);
        if (!wasKeepingAlive)
        {
            return false;
        }

        _keepAliveTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        return true;
    }

    private int ReleaseCurrentChannel()
    {
        ISessionService? channel;
        int connectionNumber;
        lock (_channelLock)
        {
            _connectionNumber++;
            connectionNumber = _connectionNumber;
            channel = _sessionChannel;
            _sessionChannel = null;
        }

        TryStopKeepAlive();
        if (channel is not null)
        {
            Release((ICommunicationObject)channel);
        }

        return connectionNumber;
    }

    private bool TryKeepChannel(ISessionService channel, int connectionNumber)
    {
        lock (_channelLock)
        {
            if (connectionNumber != _connectionNumber)
            {
                return false;
            }

            _sessionChannel = channel;
            Volatile.Write(ref _isKeepingAlive, true);
            ScheduleKeepAlive();
            return true;
        }
    }

    private void Release(ICommunicationObject channel)
    {
        StopWatching(channel);
        ChannelLifecycle.CloseOrAbort(channel);
    }

    private Exception AbortAndTranslate(ICommunicationObject channel, Exception cause)
    {
        StopWatching(channel);
        channel.Abort();
        return ServiceFailureTranslator.ToServiceCallException(cause);
    }

    private void StopWatching(ICommunicationObject channel)
    {
        channel.Faulted -= HandleChannelLost;
        channel.Closed -= HandleChannelLost;
    }

    private void HandleChannelLost(object? sender, EventArgs e)
    {
        _logger.Error("The notification channel faulted or was closed by the server.");
        OnDisconnected();
    }

    private void OnDisconnected()
    {
        if (!TryStopKeepAlive())
        {
            return;
        }

        Disconnected?.Invoke(this, EventArgs.Empty);
    }

    private void SendKeepAlive(object? state)
    {
        ISessionService? channel = _sessionChannel;
        if (channel is null)
        {
            return;
        }

        try
        {
            channel.KeepAlive();
            ScheduleKeepAliveFor(channel);
        }
        catch (CommunicationException ex)
        {
            ReportConnectionLost(ex);
        }
        catch (TimeoutException ex)
        {
            ReportConnectionLost(ex);
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The keep-alive stopped because the notification channel was closed.", ex);
        }
    }

    private void ScheduleKeepAliveFor(ISessionService channel)
    {
        lock (_channelLock)
        {
            if (IsConnected && ReferenceEquals(channel, _sessionChannel))
            {
                ScheduleKeepAlive();
            }
        }
    }

    private void ScheduleKeepAlive()
    {
        _keepAliveTimer.Change(ConnectionSignal.Interval, Timeout.InfiniteTimeSpan);
    }

    private void ReportConnectionLost(Exception cause)
    {
        _logger.Error("The server did not answer the keep-alive; the notification channel failed.", cause);
        OnDisconnected();
    }
}
