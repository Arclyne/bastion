using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Bastion.Contracts.Notifications;
using Bastion.Contracts.Notifications.Chat;
using Bastion.Contracts.Notifications.Friends;
using Bastion.Contracts.Notifications.Matches;
using Bastion.Contracts.Notifications.Rooms;
using Bastion.Domain.Common;
using Bastion.Domain.Moderation;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Chat;
using Bastion.Server.Application.Chat.LobbyChat;
using Bastion.Server.Application.Chat.MatchChat;
using Bastion.Server.Application.Friends;
using Bastion.Server.Application.Friends.Presence;
using Bastion.Server.Application.Friends.Requests;
using Bastion.Server.Application.Friends.Roster;
using Bastion.Server.Application.Matches.Closure;
using Bastion.Server.Application.Matches.Connection;
using Bastion.Server.Application.Matches.Draws;
using Bastion.Server.Application.Matches.Moves;
using Bastion.Server.Application.Matchmaking;
using Bastion.Server.Application.Matchmaking.Creation;
using Bastion.Server.Application.Matchmaking.Pool;
using Bastion.Server.Application.Moderation;
using Bastion.Server.Application.PrivateChat;
using Bastion.Server.Application.Rooms;
using Bastion.Server.Application.Rooms.Invitations;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Chat;
using Bastion.Server.Host.Friends;
using Bastion.Server.Host.Matches;
using Bastion.Server.Host.Matchmaking;
using Bastion.Server.Host.PrivateChat;
using Bastion.Server.Host.Reports;
using Bastion.Server.Host.Rooms;
using CoreWCF;
using log4net;
using InvitationEndReason = Bastion.Server.Application.Rooms.Invitations.RoomInvitationEndReason;

namespace Bastion.Server.Host.Sessions;

public sealed class NotificationChannelRegistry
    : INotificationChannelRegistry,
    IChatBroadcaster,
    IMatchChatNotifier,
    IMatchEndNotifier,
    IMatchMoveNotifier,
    IMatchConnectionNotifier,
    IMatchDrawNotifier,
    IMatchmakingNotifier,
    IPlayerPresence,
    IFriendNotifier,
    IPrivateMessageNotifier,
    IRoomNotifier,
    ISanctionNotifier,
    ISessionChannelCloser,
    IPlayingDevice
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(NotificationChannelRegistry));

    private readonly DeviceDirectory _devices = new();
    private readonly IMatchmakingPool _matchmakingPool;
    private readonly IFriendPresenceReporter _presenceReporter;
    private readonly TimeProvider _timeProvider;
    private readonly TaskScheduler _deliveryScheduler;

    public NotificationChannelRegistry(
        IMatchmakingPool matchmakingPool,
        IFriendPresenceReporter presenceReporter,
        TimeProvider timeProvider,
        TaskScheduler deliveryScheduler)
    {
        ArgumentNullException.ThrowIfNull(matchmakingPool);
        ArgumentNullException.ThrowIfNull(presenceReporter);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(deliveryScheduler);

        _matchmakingPool = matchmakingPool;
        _presenceReporter = presenceReporter;
        _timeProvider = timeProvider;
        _deliveryScheduler = deliveryScheduler;
    }

    public event EventHandler<PlayerDisconnectedEventArgs>? PlayerDisconnected;

    public bool RegisterChannel(PlayerSession session, INotificationCallback callback)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(callback);

        Lookup<NotificationSubscription> foundDevice = _devices.Find(session);
        if (foundDevice.IsFound && ReferenceEquals(foundDevice.GetValue().Callback, callback))
        {
            return true;
        }

        var callbackChannel = (ICommunicationObject)callback;
        if (callbackChannel.State != CommunicationState.Opened)
        {
            return false;
        }

        var device = new NotificationSubscription(
            session,
            callback,
            _deliveryScheduler,
            CloseChannel,
            AbortFailedChannel);
        _devices.Add(device);
        EventHandler unregisterChannel = (_, _) => UnregisterChannel(device);
        callbackChannel.Closed += unregisterChannel;
        callbackChannel.Faulted += unregisterChannel;
        if (callbackChannel.State != CommunicationState.Opened)
        {
            UnregisterChannel(device);
            return false;
        }

        _logger.Info($"Player subscribed to notifications. {Describe(session)}");
        return true;
    }

    public void CloseSessionChannels(IReadOnlyCollection<int> sessionIds)
    {
        ArgumentNullException.ThrowIfNull(sessionIds);

        IEnumerable<NotificationSubscription> closedDevices = _devices.ListAll()
            .Where(device => sessionIds.Contains(device.Session.SessionId));
        foreach (NotificationSubscription device in closedDevices)
        {
            device.CloseAfterPending();
        }
    }

    public void CloseAccountChannels(int accountId)
    {
        foreach (NotificationSubscription device in _devices.ListDevicesOf(accountId))
        {
            device.CloseAfterPending();
        }
    }

    public bool IsConnected(PlayerSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        Lookup<NotificationSubscription> foundDevice = _devices.Find(session);
        return foundDevice.IsFound;
    }

    public bool IsPlaying(PlayerSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        Lookup<NotificationSubscription> foundPlayingDevice = _devices.FindPlaying(session.AccountId);
        return foundPlayingDevice.IsFound && foundPlayingDevice.GetValue().Session == session;
    }

    public bool HasPlayingDevice(int accountId)
    {
        Lookup<NotificationSubscription> foundPlayingDevice = _devices.FindPlaying(accountId);
        return foundPlayingDevice.IsFound;
    }

    public bool HasChosenAnotherDevice(PlayerSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        return _devices.HasChosenOtherThan(session);
    }

    public void MoveTo(PlayerSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        Lookup<NotificationSubscription> foundPreviousDevice = _devices.MovePlayTo(session);
        if (!foundPreviousDevice.IsFound)
        {
            return;
        }

        _logger.Info($"A player continues on another device. {Describe(session)}");
        EndSearch(session.AccountId);
        var notification = new MatchTakenOverNotification
        {
            OccurredAt = GetUtcNow(),
        };
        NotificationSubscription previousDevice = foundPreviousDevice.GetValue();
        previousDevice.Enqueue(notification);
    }

    public void Broadcast(PostedChatLine postedLine)
    {
        ArgumentNullException.ThrowIfNull(postedLine);

        ChatMessageNotification notification = ChatTranslator.ToLobbyChatNotification(postedLine);
        int senderAccountId = postedLine.Line.Sender.AccountId;
        IEnumerable<NotificationSubscription> listeningDevices = ListLobbyChatDevices()
            .Where(device => device.AccountId != senderAccountId);
        foreach (NotificationSubscription device in listeningDevices)
        {
            device.Enqueue(notification);
        }
    }

    public int CountListeners()
    {
        IEnumerable<int> listenerAccountIds = ListLobbyChatDevices().Select(device => device.AccountId);
        int listenerCount = listenerAccountIds.Distinct().Count();
        return listenerCount;
    }

    public bool HasNotificationChannel(int accountId)
    {
        IReadOnlyList<NotificationSubscription> devices = _devices.ListDevicesOf(accountId);
        return devices.Count > 0;
    }

    public bool IsPlayerConnected(int accountId)
    {
        return HasNotificationChannel(accountId);
    }

    public void NotifyMatchFound(CreatedMatch createdMatch)
    {
        ArgumentNullException.ThrowIfNull(createdMatch);

        var notification = MatchmakingTranslator.ToMatchFoundNotification(createdMatch, GetUtcNow());
        IEnumerable<int> accountIds = createdMatch.Participants.Select(participant => participant.Player.AccountId);
        List<int> participantAccountIds = [.. accountIds];
        NotifyPlayingDevices(participantAccountIds, notification);
        ReportAbsentPlayers(participantAccountIds);
    }

    public void NotifyMatchChatMessage(
        int matchId,
        IReadOnlyCollection<int> recipientAccountIds,
        PostedChatLine postedLine)
    {
        ArgumentNullException.ThrowIfNull(recipientAccountIds);
        ArgumentNullException.ThrowIfNull(postedLine);

        MatchChatMessageNotification notification = ChatTranslator.ToMatchChatNotification(matchId, postedLine);
        NotifyPlayingDevices(recipientAccountIds, notification);
    }

    public void NotifyParticipationEnded(
        int matchId,
        IReadOnlyCollection<int> recipientAccountIds,
        ParticipationEndNotice notice)
    {
        ArgumentNullException.ThrowIfNull(recipientAccountIds);
        ArgumentNullException.ThrowIfNull(notice);

        var notification = MatchTranslator.ToParticipationEndedNotification(matchId, notice, GetUtcNow());
        NotifyPlayingDevices(recipientAccountIds, notification);
    }

    public void NotifyMatchEnded(int matchId, IReadOnlyCollection<int> recipientAccountIds, MatchEndNotice notice)
    {
        ArgumentNullException.ThrowIfNull(recipientAccountIds);
        ArgumentNullException.ThrowIfNull(notice);

        var notification = MatchTranslator.ToMatchEndedNotification(matchId, notice, GetUtcNow());
        NotifyPlayingDevices(recipientAccountIds, notification);
    }

    public void NotifyPawnMoved(int matchId, IReadOnlyCollection<int> recipientAccountIds, PawnMoveNotice notice)
    {
        ArgumentNullException.ThrowIfNull(recipientAccountIds);
        ArgumentNullException.ThrowIfNull(notice);

        var notification = MatchTranslator.ToPawnMovedNotification(matchId, notice, GetUtcNow());
        NotifyPlayingDevices(recipientAccountIds, notification);
    }

    public void NotifyWallPlaced(int matchId, IReadOnlyCollection<int> recipientAccountIds, WallPlacementNotice notice)
    {
        ArgumentNullException.ThrowIfNull(recipientAccountIds);
        ArgumentNullException.ThrowIfNull(notice);

        var notification = MatchTranslator.ToWallPlacedNotification(matchId, notice, GetUtcNow());
        NotifyPlayingDevices(recipientAccountIds, notification);
    }

    public void NotifyOpponentDisconnected(
        int matchId,
        IReadOnlyCollection<int> recipientAccountIds,
        OpponentDisconnection disconnection)
    {
        ArgumentNullException.ThrowIfNull(recipientAccountIds);
        ArgumentNullException.ThrowIfNull(disconnection);

        var notification = new OpponentDisconnectedNotification
        {
            MatchId = matchId,
            TurnOrder = disconnection.TurnOrder,
            OccurredAt = disconnection.DisconnectedAt,
        };
        NotifyPlayingDevices(recipientAccountIds, notification);
    }

    public void NotifyOpponentReconnected(int matchId, IReadOnlyCollection<int> recipientAccountIds, byte turnOrder)
    {
        ArgumentNullException.ThrowIfNull(recipientAccountIds);

        var notification = new OpponentReconnectedNotification
        {
            MatchId = matchId,
            TurnOrder = turnOrder,
            OccurredAt = GetUtcNow(),
        };
        NotifyPlayingDevices(recipientAccountIds, notification);
    }

    public void NotifyDrawOffered(int matchId, IReadOnlyCollection<int> recipientAccountIds, byte offererTurnOrder)
    {
        ArgumentNullException.ThrowIfNull(recipientAccountIds);

        var notification = new DrawOfferedNotification
        {
            MatchId = matchId,
            OffererTurnOrder = offererTurnOrder,
            OccurredAt = GetUtcNow(),
        };
        NotifyPlayingDevices(recipientAccountIds, notification);
    }

    public void NotifyDrawRejected(int matchId, IReadOnlyCollection<int> recipientAccountIds)
    {
        ArgumentNullException.ThrowIfNull(recipientAccountIds);

        var notification = new DrawRejectedNotification
        {
            MatchId = matchId,
            OccurredAt = GetUtcNow(),
        };
        NotifyPlayingDevices(recipientAccountIds, notification);
    }

    public void NotifyDrawExpired(int matchId, IReadOnlyCollection<int> recipientAccountIds)
    {
        ArgumentNullException.ThrowIfNull(recipientAccountIds);

        var notification = new DrawOfferExpiredNotification
        {
            MatchId = matchId,
            OccurredAt = GetUtcNow(),
        };
        NotifyPlayingDevices(recipientAccountIds, notification);
    }

    public void NotifyPresenceRequested(PresenceRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var notification = MatchmakingTranslator.ToPresenceRequestedNotification(request, GetUtcNow());
        NotifyPlayingDevice(request.AccountId, notification);
    }

    public void NotifySearchEnded(int accountId, SearchEndReason reason)
    {
        var notification = MatchmakingTranslator.ToSearchEndedNotification(reason, GetUtcNow());
        NotifyPlayingDevice(accountId, notification);
    }

    public void NotifyPresenceChanged(IReadOnlyList<int> recipientAccountIds, FriendPresenceChange change)
    {
        ArgumentNullException.ThrowIfNull(recipientAccountIds);
        ArgumentNullException.ThrowIfNull(change);

        FriendPresenceNotification notification = FriendshipTranslator.ToPresenceNotification(change, GetUtcNow());
        foreach (int accountId in recipientAccountIds)
        {
            NotifyEveryDevice(accountId, notification);
        }
    }

    public void NotifyFriendshipRequested(int recipientAccountId, FriendRequestSummary request)
    {
        ArgumentNullException.ThrowIfNull(request);

        FriendRequestNotification notification = FriendshipTranslator.ToRequestNotification(request, GetUtcNow());
        NotifyEveryDevice(recipientAccountId, notification);
    }

    public void NotifyFriendshipStarted(int recipientAccountId, PlayerIdentity friend)
    {
        ArgumentNullException.ThrowIfNull(friend);

        var notification = FriendshipTranslator.ToFriendshipStartedNotification(friend, GetUtcNow());
        NotifyEveryDevice(recipientAccountId, notification);
    }

    public void NotifyPrivateMessage(PrivateMessageDelivery delivery)
    {
        ArgumentNullException.ThrowIfNull(delivery);

        int recipientAccountId = delivery.Message.RecipientId
            ?? throw new InvalidOperationException("A private message has no recipient.");
        var notification = PrivateChatTranslator.ToPrivateMessageNotification(delivery);
        NotifyEveryDevice(recipientAccountId, notification);
    }

    public void NotifyRoomUpdated(RoomSnapshot room, int originAccountId)
    {
        ArgumentNullException.ThrowIfNull(room);

        RoomUpdatedNotification notification = RoomTranslator.ToUpdatedNotification(room, GetUtcNow());
        NotifyPlayingDevices(room.ListAccountIdsExcept(originAccountId), notification);
    }

    public void NotifyRoomClosed(RoomSnapshot room, int originAccountId)
    {
        ArgumentNullException.ThrowIfNull(room);

        RoomClosedNotification notification = RoomTranslator.ToClosedNotification(
            room,
            RoomClosedReason.HostLeft,
            GetUtcNow());
        NotifyPlayingDevices(room.ListAccountIdsExcept(originAccountId), notification);
    }

    public void NotifyIdleRoomClosed(RoomSnapshot room)
    {
        ArgumentNullException.ThrowIfNull(room);

        RoomClosedNotification notification = RoomTranslator.ToClosedNotification(
            room,
            RoomClosedReason.Idle,
            GetUtcNow());
        IEnumerable<int> memberAccountIds = room.Members.Select(member => member.AccountId);
        NotifyPlayingDevices(memberAccountIds, notification);
    }

    public void NotifyKicked(RoomSnapshot room, int kickedAccountId)
    {
        ArgumentNullException.ThrowIfNull(room);

        RoomClosedNotification notification = RoomTranslator.ToClosedNotification(
            room,
            RoomClosedReason.Kicked,
            GetUtcNow());
        NotifyPlayingDevice(kickedAccountId, notification);
    }

    public void NotifyInvited(RoomSnapshot room, InvitationSnapshot invitation)
    {
        ArgumentNullException.ThrowIfNull(room);
        ArgumentNullException.ThrowIfNull(invitation);

        var notification = RoomTranslator.ToRoomInvitationNotification(room, invitation, GetUtcNow());
        NotifyEveryDevice(invitation.AccountId, notification);
    }

    public void NotifyInvitationEnded(EndedInvitation endedInvitation)
    {
        ArgumentNullException.ThrowIfNull(endedInvitation);

        var notification = RoomTranslator.ToRoomInvitationEndedNotification(endedInvitation, GetUtcNow());
        int hostAccountId = endedInvitation.Room.GetHost().AccountId;
        int inviteeAccountId = endedInvitation.Invitation.AccountId;
        bool isNewsForHost = endedInvitation.Reason is InvitationEndReason.Declined or InvitationEndReason.Expired;
        if (isNewsForHost)
        {
            NotifyPlayingDevice(hostAccountId, notification);
        }

        NotifyEveryDevice(inviteeAccountId, notification);
    }

    public void NotifySanctionApplied(Sanction sanction)
    {
        ArgumentNullException.ThrowIfNull(sanction);

        var notification = ReportTranslator.ToSanctionAppliedNotification(sanction, GetUtcNow());
        NotifyEveryDevice(sanction.AccountId, notification);
    }

    private IEnumerable<NotificationSubscription> ListLobbyChatDevices()
    {
        IReadOnlyList<NotificationSubscription> devices = _devices.ListAll();
        return devices.Where(device => !device.Session.IsGuest);
    }

    private void NotifyPlayingDevices(IEnumerable<int> accountIds, Notification notification)
    {
        foreach (int accountId in accountIds)
        {
            NotifyPlayingDevice(accountId, notification);
        }
    }

    private void NotifyPlayingDevice(int accountId, Notification notification)
    {
        Lookup<NotificationSubscription> foundDevice = _devices.FindPlaying(accountId);
        if (foundDevice.IsFound)
        {
            NotificationSubscription playingDevice = foundDevice.GetValue();
            playingDevice.Enqueue(notification);
        }
    }

    private void ReportAbsentPlayers(IEnumerable<int> accountIds)
    {
        IEnumerable<int> absentAccountIds = accountIds.Where(accountId => !_devices.FindPlaying(accountId).IsFound);
        foreach (int accountId in absentAccountIds)
        {
            _logger.Info($"A player was away when their match was created. AccountId={accountId}");
            var disconnection = new PlayerDisconnectedEventArgs(accountId)
            {
                HasOtherDevices = HasNotificationChannel(accountId),
            };
            OnPlayerDisconnected(disconnection);
        }
    }

    private void NotifyEveryDevice(int accountId, Notification notification)
    {
        foreach (NotificationSubscription device in _devices.ListDevicesOf(accountId))
        {
            device.Enqueue(notification);
        }
    }

    private void CloseChannel(NotificationSubscription device)
    {
        _logger.Info($"The notifications of a closed session were stopped. {Describe(device.Session)}");
        var callbackChannel = (ICommunicationObject)device.Callback;
        callbackChannel.Abort();
        UnregisterChannel(device);
    }

    private void AbortFailedChannel(NotificationSubscription device, Exception cause)
    {
        _logger.Warn($"A notification could not be delivered. {Describe(device.Session)}", cause);
        if (cause is not ObjectDisposedException)
        {
            var callbackChannel = (ICommunicationObject)device.Callback;
            callbackChannel.Abort();
        }

        UnregisterChannel(device);
    }

    private void UnregisterChannel(NotificationSubscription device)
    {
        DeviceRemoval removal = _devices.Remove(device);
        if (!removal.IsRemoved)
        {
            return;
        }

        _logger.Info($"Player unsubscribed from notifications. {Describe(device.Session)}");
        if (!removal.HasOtherDevices)
        {
            _presenceReporter.ReportDisconnected(device.AccountId);
        }

        Lookup<NotificationSubscription> foundPlayingDevice = _devices.FindPlaying(device.AccountId);
        if (!removal.HasPlayingDevice && !foundPlayingDevice.IsFound)
        {
            StopPlaying(device, removal.HasOtherDevices);
        }
    }

    private void StopPlaying(NotificationSubscription device, bool hasOtherDevices)
    {
        EndSearch(device.AccountId);
        var disconnection = new PlayerDisconnectedEventArgs(device.AccountId)
        {
            HasOtherDevices = hasOtherDevices,
            IsSessionClosed = device.IsClosing,
        };
        OnPlayerDisconnected(disconnection);
    }

    private void EndSearch(int accountId)
    {
        if (_matchmakingPool.TryRemove(accountId))
        {
            _logger.Info($"Match search ended because its device stopped playing. AccountId={accountId}");
        }
    }

    private void OnPlayerDisconnected(PlayerDisconnectedEventArgs e)
    {
        PlayerDisconnected?.Invoke(this, e);
    }

    private static string Describe(PlayerSession session)
    {
        return $"AccountId={session.AccountId}; SessionId={session.SessionId}";
    }

    private DateTime GetUtcNow()
    {
        return _timeProvider.GetUtcNow().UtcDateTime;
    }
}
