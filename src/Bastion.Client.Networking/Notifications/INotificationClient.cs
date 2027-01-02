using System;
using Bastion.Client.Networking.Notifications.Chat;
using Bastion.Client.Networking.Notifications.Friends;
using Bastion.Client.Networking.Notifications.Matches;
using Bastion.Client.Networking.Notifications.Matchmaking;
using Bastion.Client.Networking.Notifications.Rooms;

namespace Bastion.Client.Networking.Notifications;

public interface INotificationClient
{
    bool IsConnected { get; }

    event EventHandler<ChatMessagePostedEventArgs>? ChatMessagePosted;

    event EventHandler<MatchChatMessagePostedEventArgs>? MatchChatMessagePosted;

    event EventHandler<ParticipationEndedEventArgs>? ParticipationEnded;

    event EventHandler<MatchEndedEventArgs>? MatchEnded;

    event EventHandler<PawnMovedEventArgs>? PawnMoved;

    event EventHandler<WallPlacedEventArgs>? WallPlaced;

    event EventHandler<OpponentConnectionEventArgs>? OpponentDisconnected;

    event EventHandler<OpponentConnectionEventArgs>? OpponentReconnected;

    event EventHandler? MatchTakenOver;

    event EventHandler<DrawEventArgs>? DrawOffered;

    event EventHandler<DrawEventArgs>? DrawRejected;

    event EventHandler<DrawEventArgs>? DrawOfferExpired;

    event EventHandler<MatchFoundEventArgs>? MatchFound;

    event EventHandler<PresenceRequestedEventArgs>? PresenceRequested;

    event EventHandler<SearchEndedEventArgs>? SearchEnded;

    event EventHandler<FriendPresenceChangedEventArgs>? FriendPresenceChanged;

    event EventHandler<FriendshipRequestedEventArgs>? FriendshipRequested;

    event EventHandler<FriendshipStartedEventArgs>? FriendshipStarted;

    event EventHandler<PrivateMessagePostedEventArgs>? PrivateMessagePosted;

    event EventHandler<RoomUpdatedEventArgs>? RoomUpdated;

    event EventHandler<RoomClosedEventArgs>? RoomClosed;

    event EventHandler<RoomInvitationStartedEventArgs>? RoomInvitationStarted;

    event EventHandler<RoomInvitationEndedEventArgs>? RoomInvitationEnded;

    event EventHandler<SanctionAppliedEventArgs>? SanctionApplied;

    event EventHandler? Disconnected;

    void Connect(string sessionToken);

    void Disconnect();

    void Abort();
}
