using System;
using System.Collections.Concurrent;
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
    ISessionChannelCloser
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(NotificationChannelRegistry));

    private readonly ConcurrentDictionary<int, NotificationSubscription> _subscriptionsByAccountId = new();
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

        NotificationSubscription? currentSubscription = _subscriptionsByAccountId.GetValueOrDefault(session.AccountId);
        if (currentSubscription is not null && ReferenceEquals(currentSubscription.Callback, callback))
        {
            return true;
        }

        var subscription = new NotificationSubscription(
            session,
            callback,
            _deliveryScheduler,
            CloseChannel,
            AbortFailedChannel);
        Lookup<NotificationSubscription> foundReplacedSubscription =
            ReplaceSubscription(session.AccountId, subscription);
        var callbackChannel = (ICommunicationObject)callback;
        EventHandler unregisterChannel = (_, _) => UnregisterChannel(session.AccountId, subscription);
        callbackChannel.Closed += unregisterChannel;
        callbackChannel.Faulted += unregisterChannel;
        if (foundReplacedSubscription.IsFound)
        {
            NotificationSubscription replacedSubscription = foundReplacedSubscription.GetValue();
            TakeOverChannel(session.AccountId, replacedSubscription);
        }

        if (callbackChannel.State != CommunicationState.Opened)
        {
            UnregisterChannel(session.AccountId, subscription);
            return false;
        }

        _logger.Info($"Player subscribed to notifications. AccountId={session.AccountId}");
        return true;
    }

    public void CloseSessionChannels(IReadOnlyCollection<int> sessionIds)
    {
        ArgumentNullException.ThrowIfNull(sessionIds);

        IEnumerable<NotificationSubscription> closedSubscriptions = _subscriptionsByAccountId.Values
            .Where(subscription => sessionIds.Contains(subscription.Session.SessionId));
        foreach (NotificationSubscription subscription in closedSubscriptions)
        {
            subscription.CloseAfterPending();
        }
    }

    public void CloseAccountChannels(int accountId)
    {
        NotificationSubscription? subscription = _subscriptionsByAccountId.GetValueOrDefault(accountId);
        subscription?.CloseAfterPending();
    }

    public void Broadcast(PostedChatLine postedLine)
    {
        ArgumentNullException.ThrowIfNull(postedLine);

        ChatMessageNotification notification = ChatTranslator.ToLobbyChatNotification(postedLine);
        int senderAccountId = postedLine.Line.Sender.AccountId;
        foreach ((int accountId, NotificationSubscription subscription) in _subscriptionsByAccountId)
        {
            if (accountId != senderAccountId)
            {
                subscription.Enqueue(notification);
            }
        }
    }

    public int CountListeners()
    {
        return _subscriptionsByAccountId.Count;
    }

    public bool HasNotificationChannel(int accountId)
    {
        return _subscriptionsByAccountId.ContainsKey(accountId);
    }

    public bool IsPlayerConnected(int accountId)
    {
        return HasNotificationChannel(accountId);
    }

    public void NotifyMatchFound(CreatedMatch createdMatch)
    {
        ArgumentNullException.ThrowIfNull(createdMatch);

        var notification = MatchmakingTranslator.ToMatchFoundNotification(createdMatch, GetUtcNow());
        foreach (CreatedMatchParticipant participant in createdMatch.Participants)
        {
            NotifyPlayer(participant.Player.AccountId, notification);
        }
    }

    public void NotifyMatchChatMessage(
        int matchId,
        IReadOnlyCollection<int> recipientAccountIds,
        PostedChatLine postedLine)
    {
        ArgumentNullException.ThrowIfNull(recipientAccountIds);
        ArgumentNullException.ThrowIfNull(postedLine);

        MatchChatMessageNotification notification = ChatTranslator.ToMatchChatNotification(matchId, postedLine);
        NotifyPlayers(recipientAccountIds, notification);
    }

    public void NotifyParticipationEnded(
        int matchId,
        IReadOnlyCollection<int> recipientAccountIds,
        ParticipationEndNotice notice)
    {
        ArgumentNullException.ThrowIfNull(recipientAccountIds);
        ArgumentNullException.ThrowIfNull(notice);

        var notification = MatchTranslator.ToParticipationEndedNotification(matchId, notice, GetUtcNow());
        NotifyPlayers(recipientAccountIds, notification);
    }

    public void NotifyMatchEnded(int matchId, IReadOnlyCollection<int> recipientAccountIds, MatchEndNotice notice)
    {
        ArgumentNullException.ThrowIfNull(recipientAccountIds);
        ArgumentNullException.ThrowIfNull(notice);

        var notification = MatchTranslator.ToMatchEndedNotification(matchId, notice, GetUtcNow());
        NotifyPlayers(recipientAccountIds, notification);
    }

    public void NotifyPawnMoved(int matchId, IReadOnlyCollection<int> recipientAccountIds, PawnMoveNotice notice)
    {
        ArgumentNullException.ThrowIfNull(recipientAccountIds);
        ArgumentNullException.ThrowIfNull(notice);

        var notification = MatchTranslator.ToPawnMovedNotification(matchId, notice, GetUtcNow());
        NotifyPlayers(recipientAccountIds, notification);
    }

    public void NotifyWallPlaced(int matchId, IReadOnlyCollection<int> recipientAccountIds, WallPlacementNotice notice)
    {
        ArgumentNullException.ThrowIfNull(recipientAccountIds);
        ArgumentNullException.ThrowIfNull(notice);

        var notification = MatchTranslator.ToWallPlacedNotification(matchId, notice, GetUtcNow());
        NotifyPlayers(recipientAccountIds, notification);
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
        NotifyPlayers(recipientAccountIds, notification);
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
        NotifyPlayers(recipientAccountIds, notification);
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
        NotifyPlayers(recipientAccountIds, notification);
    }

    public void NotifyDrawRejected(int matchId, IReadOnlyCollection<int> recipientAccountIds)
    {
        ArgumentNullException.ThrowIfNull(recipientAccountIds);

        var notification = new DrawRejectedNotification
        {
            MatchId = matchId,
            OccurredAt = GetUtcNow(),
        };
        NotifyPlayers(recipientAccountIds, notification);
    }

    public void NotifyDrawExpired(int matchId, IReadOnlyCollection<int> recipientAccountIds)
    {
        ArgumentNullException.ThrowIfNull(recipientAccountIds);

        var notification = new DrawOfferExpiredNotification
        {
            MatchId = matchId,
            OccurredAt = GetUtcNow(),
        };
        NotifyPlayers(recipientAccountIds, notification);
    }

    public void NotifyPresenceRequested(PresenceRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var notification = MatchmakingTranslator.ToPresenceRequestedNotification(request, GetUtcNow());
        NotifyPlayer(request.AccountId, notification);
    }

    public void NotifySearchEnded(int accountId, SearchEndReason reason)
    {
        var notification = MatchmakingTranslator.ToSearchEndedNotification(reason, GetUtcNow());
        NotifyPlayer(accountId, notification);
    }

    public void NotifyPresenceChanged(IReadOnlyList<int> recipientAccountIds, FriendPresenceChange change)
    {
        ArgumentNullException.ThrowIfNull(recipientAccountIds);
        ArgumentNullException.ThrowIfNull(change);

        FriendPresenceNotification notification = FriendshipTranslator.ToPresenceNotification(change, GetUtcNow());
        NotifyPlayers(recipientAccountIds, notification);
    }

    public void NotifyFriendshipRequested(int recipientAccountId, FriendRequestSummary request)
    {
        ArgumentNullException.ThrowIfNull(request);

        FriendRequestNotification notification = FriendshipTranslator.ToRequestNotification(request, GetUtcNow());
        NotifyPlayer(recipientAccountId, notification);
    }

    public void NotifyFriendshipStarted(int recipientAccountId, PlayerIdentity friend)
    {
        ArgumentNullException.ThrowIfNull(friend);

        var notification = FriendshipTranslator.ToFriendshipStartedNotification(friend, GetUtcNow());
        NotifyPlayer(recipientAccountId, notification);
    }

    public void NotifyPrivateMessage(PrivateMessageDelivery delivery)
    {
        ArgumentNullException.ThrowIfNull(delivery);

        int recipientAccountId = delivery.Message.RecipientId
            ?? throw new InvalidOperationException("A private message has no recipient.");
        var notification = PrivateChatTranslator.ToPrivateMessageNotification(delivery);
        NotifyPlayer(recipientAccountId, notification);
    }

    public void NotifyRoomUpdated(RoomSnapshot room, int originAccountId)
    {
        ArgumentNullException.ThrowIfNull(room);

        RoomUpdatedNotification notification = RoomTranslator.ToUpdatedNotification(room, GetUtcNow());
        NotifyPlayers(room.ListAccountIdsExcept(originAccountId), notification);
    }

    public void NotifyRoomClosed(RoomSnapshot room, int originAccountId)
    {
        ArgumentNullException.ThrowIfNull(room);

        RoomClosedNotification notification = RoomTranslator.ToClosedNotification(
            room,
            RoomClosedReason.HostLeft,
            GetUtcNow());
        NotifyPlayers(room.ListAccountIdsExcept(originAccountId), notification);
    }

    public void NotifyKicked(RoomSnapshot room, int kickedAccountId)
    {
        ArgumentNullException.ThrowIfNull(room);

        RoomClosedNotification notification = RoomTranslator.ToClosedNotification(
            room,
            RoomClosedReason.Kicked,
            GetUtcNow());
        NotifyPlayer(kickedAccountId, notification);
    }

    public void NotifyInvited(RoomSnapshot room, InvitationSnapshot invitation)
    {
        ArgumentNullException.ThrowIfNull(room);
        ArgumentNullException.ThrowIfNull(invitation);

        var notification = RoomTranslator.ToRoomInvitationNotification(room, invitation, GetUtcNow());
        NotifyPlayer(invitation.AccountId, notification);
    }

    public void NotifyInvitationEnded(EndedInvitation endedInvitation)
    {
        ArgumentNullException.ThrowIfNull(endedInvitation);

        var notification = RoomTranslator.ToRoomInvitationEndedNotification(endedInvitation, GetUtcNow());
        int hostAccountId = endedInvitation.Room.GetHost().AccountId;
        int inviteeAccountId = endedInvitation.Invitation.AccountId;
        if (endedInvitation.Reason != InvitationEndReason.Withdrawn)
        {
            NotifyPlayer(hostAccountId, notification);
        }

        if (endedInvitation.Reason != InvitationEndReason.Declined)
        {
            NotifyPlayer(inviteeAccountId, notification);
        }
    }

    public void NotifySanctionApplied(Sanction sanction)
    {
        ArgumentNullException.ThrowIfNull(sanction);

        var notification = ReportTranslator.ToSanctionAppliedNotification(sanction, GetUtcNow());
        NotifyPlayer(sanction.AccountId, notification);
    }

    private Lookup<NotificationSubscription> ReplaceSubscription(int accountId, NotificationSubscription subscription)
    {
        while (true)
        {
            if (_subscriptionsByAccountId.TryGetValue(accountId, out NotificationSubscription? currentSubscription))
            {
                if (_subscriptionsByAccountId.TryUpdate(accountId, subscription, currentSubscription))
                {
                    return Lookup.Found(currentSubscription);
                }
            }
            else if (_subscriptionsByAccountId.TryAdd(accountId, subscription))
            {
                return Lookup.Missing<NotificationSubscription>($"AccountId={accountId}");
            }
        }
    }

    private void TakeOverChannel(int accountId, NotificationSubscription replacedSubscription)
    {
        var replacedChannel = (ICommunicationObject)replacedSubscription.Callback;
        if (replacedChannel.State != CommunicationState.Opened)
        {
            return;
        }

        _logger.Info($"The notifications of a player moved to another device. AccountId={accountId}");
        var notification = new MatchTakenOverNotification
        {
            OccurredAt = GetUtcNow(),
        };
        replacedSubscription.Enqueue(notification);
    }

    private void NotifyPlayers(IEnumerable<int> accountIds, Notification notification)
    {
        foreach (int accountId in accountIds)
        {
            NotifyPlayer(accountId, notification);
        }
    }

    private void NotifyPlayer(int accountId, Notification notification)
    {
        NotificationSubscription? subscription = _subscriptionsByAccountId.GetValueOrDefault(accountId);
        subscription?.Enqueue(notification);
    }

    private void CloseChannel(NotificationSubscription subscription)
    {
        _logger.Info(
            "The notifications of a closed session were stopped. " +
            $"AccountId={subscription.AccountId}; SessionId={subscription.Session.SessionId}");
        var callbackChannel = (ICommunicationObject)subscription.Callback;
        callbackChannel.Abort();
        UnregisterChannel(subscription.AccountId, subscription);
    }

    private void AbortFailedChannel(NotificationSubscription subscription, Exception cause)
    {
        _logger.Warn($"A notification could not be delivered. AccountId={subscription.AccountId}", cause);
        if (cause is not ObjectDisposedException)
        {
            var callbackChannel = (ICommunicationObject)subscription.Callback;
            callbackChannel.Abort();
        }

        UnregisterChannel(subscription.AccountId, subscription);
    }

    private void UnregisterChannel(int accountId, NotificationSubscription subscription)
    {
        var registration = new KeyValuePair<int, NotificationSubscription>(accountId, subscription);
        if (!_subscriptionsByAccountId.TryRemove(registration))
        {
            return;
        }

        _logger.Info($"Player unsubscribed from notifications. AccountId={accountId}");
        _presenceReporter.ReportDisconnected(accountId);

        if (_matchmakingPool.TryRemove(accountId))
        {
            _logger.Info($"Match search ended because the player disconnected. AccountId={accountId}");
        }

        var disconnection = new PlayerDisconnectedEventArgs(accountId);
        OnPlayerDisconnected(disconnection);
    }

    private void OnPlayerDisconnected(PlayerDisconnectedEventArgs e)
    {
        PlayerDisconnected?.Invoke(this, e);
    }

    private DateTime GetUtcNow()
    {
        return _timeProvider.GetUtcNow().UtcDateTime;
    }
}
