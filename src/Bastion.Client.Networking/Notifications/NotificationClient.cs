using System;
using System.ServiceModel;
using System.Threading;
using Bastion.Client.Networking.Channels;
using Bastion.Contracts.Sessions;
using log4net;

namespace Bastion.Client.Networking.Notifications;

public sealed class NotificationClient : INotificationClient, IDisposable
{
    private const int KeepAliveSeconds = 60;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(NotificationClient));
    private static readonly TimeSpan _keepAliveInterval = TimeSpan.FromSeconds(KeepAliveSeconds);

    private readonly NotificationCallback _notificationCallback;
    private readonly ISessionChannelFactory _sessionChannelFactory;
    private readonly ITimer _keepAliveTimer;
    private ISessionService? _sessionChannel;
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

    public event EventHandler<ChatMessageReceivedEventArgs>? ChatMessageReceived
    {
        add => _notificationCallback.ChatMessageReceived += value;
        remove => _notificationCallback.ChatMessageReceived -= value;
    }

    public event EventHandler<MatchChatMessageReceivedEventArgs>? MatchChatMessageReceived
    {
        add => _notificationCallback.MatchChatMessageReceived += value;
        remove => _notificationCallback.MatchChatMessageReceived -= value;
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

    public event EventHandler<FriendRequestReceivedEventArgs>? FriendRequestReceived
    {
        add => _notificationCallback.FriendRequestReceived += value;
        remove => _notificationCallback.FriendRequestReceived -= value;
    }

    public event EventHandler<FriendshipStartedEventArgs>? FriendshipStarted
    {
        add => _notificationCallback.FriendshipStarted += value;
        remove => _notificationCallback.FriendshipStarted -= value;
    }

    public event EventHandler<PrivateMessageReceivedEventArgs>? PrivateMessageReceived
    {
        add => _notificationCallback.PrivateMessageReceived += value;
        remove => _notificationCallback.PrivateMessageReceived -= value;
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

    public event EventHandler<RoomInvitationReceivedEventArgs>? RoomInvitationReceived
    {
        add => _notificationCallback.RoomInvitationReceived += value;
        remove => _notificationCallback.RoomInvitationReceived -= value;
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

        Disconnect();
        ISessionService channel = _sessionChannelFactory.CreateChannel();
        try
        {
            channel.Subscribe(sessionToken);
        }
        catch (CommunicationException ex)
        {
            throw AbortAndTranslate(channel, ex);
        }
        catch (TimeoutException ex)
        {
            throw AbortAndTranslate(channel, ex);
        }

        var communicationObject = (ICommunicationObject)channel;
        communicationObject.Faulted += HandleChannelFaulted;
        _sessionChannel = channel;
        Volatile.Write(ref _isKeepingAlive, true);
        _keepAliveTimer.Change(_keepAliveInterval, _keepAliveInterval);
    }

    public void Disconnect()
    {
        TryStopKeepAlive();
        if (_sessionChannel is null)
        {
            return;
        }

        var communicationObject = (ICommunicationObject)_sessionChannel;
        communicationObject.Faulted -= HandleChannelFaulted;
        _sessionChannel = null;
        ChannelLifecycle.CloseOrAbort(communicationObject);
    }

    public void Dispose()
    {
        Disconnect();
        _keepAliveTimer.Dispose();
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

    private static Exception AbortAndTranslate(ISessionService channel, Exception cause)
    {
        var communicationObject = (ICommunicationObject)channel;
        communicationObject.Abort();
        return ServiceFailureTranslator.ToServiceCallException(cause);
    }

    private void HandleChannelFaulted(object? sender, EventArgs e)
    {
        _logger.Error("The notification channel faulted.");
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

    private void ReportConnectionLost(Exception cause)
    {
        _logger.Error("The keep-alive could not be sent; the notification channel failed.", cause);
        OnDisconnected();
    }
}
