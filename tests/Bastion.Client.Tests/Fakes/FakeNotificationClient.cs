using System;
using Bastion.Client.Networking.Notifications;
using Bastion.Client.Networking.Notifications.Chat;
using Bastion.Client.Networking.Notifications.Friends;
using Bastion.Client.Networking.Notifications.Matches;
using Bastion.Client.Networking.Notifications.Matchmaking;
using Bastion.Client.Networking.Notifications.Rooms;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeNotificationClient : INotificationClient
{
    public event EventHandler<ChatMessagePostedEventArgs>? ChatMessagePosted;

    public event EventHandler<MatchChatMessagePostedEventArgs>? MatchChatMessagePosted;

    public event EventHandler<ParticipationEndedEventArgs>? ParticipationEnded;

    public event EventHandler<MatchEndedEventArgs>? MatchEnded;

    public event EventHandler<PawnMovedEventArgs>? PawnMoved;

    public event EventHandler<WallPlacedEventArgs>? WallPlaced;

    public event EventHandler<MatchFoundEventArgs>? MatchFound;

    public event EventHandler<PresenceRequestedEventArgs>? PresenceRequested;

    public event EventHandler<SearchEndedEventArgs>? SearchEnded;

    public event EventHandler<FriendPresenceChangedEventArgs>? FriendPresenceChanged;

    public event EventHandler<FriendshipRequestedEventArgs>? FriendshipRequested;

    public event EventHandler<FriendshipStartedEventArgs>? FriendshipStarted;

    public event EventHandler<PrivateMessagePostedEventArgs>? PrivateMessagePosted;

    public event EventHandler<RoomUpdatedEventArgs>? RoomUpdated;

    public event EventHandler<RoomClosedEventArgs>? RoomClosed;

    public event EventHandler<RoomInvitationStartedEventArgs>? RoomInvitationStarted;

    public event EventHandler<RoomInvitationEndedEventArgs>? RoomInvitationEnded;

    public event EventHandler? Disconnected;

    public event EventHandler<OpponentConnectionEventArgs>? OpponentDisconnected;

    public event EventHandler<OpponentConnectionEventArgs>? OpponentReconnected;

    public event EventHandler? MatchTakenOver;

    public event EventHandler<DrawEventArgs>? DrawOffered;

    public event EventHandler<DrawEventArgs>? DrawRejected;

    public event EventHandler<DrawEventArgs>? DrawOfferExpired;

    public event EventHandler<SanctionAppliedEventArgs>? SanctionApplied;

    public Exception? ConnectFailure { get; set; }

    public int ConnectCount { get; private set; }

    public Action? ConnectStarted { get; set; }

    public Action? ConnectFinished { get; set; }

    public bool IsConnected { get; set; }

    public void Connect(string sessionToken)
    {
        ConnectStarted?.Invoke();
        if (ConnectFailure is not null)
        {
            throw ConnectFailure;
        }

        ConnectCount++;
        IsConnected = true;
        ConnectFinished?.Invoke();
    }

    public void LoseChannelSilently()
    {
        IsConnected = false;
    }

    public void Disconnect()
    {
    }

    public void Abort()
    {
    }

    public void RaiseDisconnected()
    {
        IsConnected = false;
        Disconnected?.Invoke(this, EventArgs.Empty);
    }

    public void RaiseFriendPresenceChanged(FriendPresenceChangedEventArgs e)
    {
        FriendPresenceChanged?.Invoke(this, e);
    }

    public void RaiseFriendshipRequested(FriendshipRequestedEventArgs e)
    {
        FriendshipRequested?.Invoke(this, e);
    }

    public void RaiseFriendshipStarted(FriendshipStartedEventArgs e)
    {
        FriendshipStarted?.Invoke(this, e);
    }

    public void RaiseSanctionApplied(SanctionAppliedEventArgs e)
    {
        SanctionApplied?.Invoke(this, e);
    }

    public void RaiseMatchChatMessagePosted(MatchChatMessagePostedEventArgs e)
    {
        MatchChatMessagePosted?.Invoke(this, e);
    }

    public void RaiseParticipationEnded(ParticipationEndedEventArgs e)
    {
        ParticipationEnded?.Invoke(this, e);
    }

    public void RaiseMatchEnded(MatchEndedEventArgs e)
    {
        MatchEnded?.Invoke(this, e);
    }

    public void RaisePawnMoved(PawnMovedEventArgs e)
    {
        PawnMoved?.Invoke(this, e);
    }

    public void RaiseWallPlaced(WallPlacedEventArgs e)
    {
        WallPlaced?.Invoke(this, e);
    }

    public void RaiseOpponentDisconnected(OpponentConnectionEventArgs e)
    {
        OpponentDisconnected?.Invoke(this, e);
    }

    public void RaiseOpponentReconnected(OpponentConnectionEventArgs e)
    {
        OpponentReconnected?.Invoke(this, e);
    }

    public void RaiseDrawOffered(DrawEventArgs e)
    {
        DrawOffered?.Invoke(this, e);
    }

    public void RaiseDrawRejected(DrawEventArgs e)
    {
        DrawRejected?.Invoke(this, e);
    }

    public void RaiseDrawOfferExpired(DrawEventArgs e)
    {
        DrawOfferExpired?.Invoke(this, e);
    }

    public void RaiseMatchFound(MatchFoundEventArgs e)
    {
        MatchFound?.Invoke(this, e);
    }

    public void RaisePresenceRequested(PresenceRequestedEventArgs e)
    {
        PresenceRequested?.Invoke(this, e);
    }

    public void RaiseSearchEnded(SearchEndedEventArgs e)
    {
        SearchEnded?.Invoke(this, e);
    }

    public void RaiseRoomUpdated(RoomUpdatedEventArgs e)
    {
        RoomUpdated?.Invoke(this, e);
    }

    public void RaiseRoomClosed(RoomClosedEventArgs e)
    {
        RoomClosed?.Invoke(this, e);
    }

    public void RaiseRoomInvitationStarted(RoomInvitationStartedEventArgs e)
    {
        RoomInvitationStarted?.Invoke(this, e);
    }

    public void RaiseRoomInvitationEnded(RoomInvitationEndedEventArgs e)
    {
        RoomInvitationEnded?.Invoke(this, e);
    }

    public void RaiseMatchTakenOver()
    {
        MatchTakenOver?.Invoke(this, EventArgs.Empty);
    }

    public bool HasAnySubscribers()
    {
        var handlers = new Delegate?[]
        {
            ChatMessagePosted,
            MatchChatMessagePosted,
            ParticipationEnded,
            MatchEnded,
            PawnMoved,
            WallPlaced,
            MatchFound,
            PresenceRequested,
            SearchEnded,
            FriendPresenceChanged,
            FriendshipRequested,
            FriendshipStarted,
            PrivateMessagePosted,
            RoomUpdated,
            RoomClosed,
            RoomInvitationStarted,
            RoomInvitationEnded,
            Disconnected,
            OpponentDisconnected,
            OpponentReconnected,
            MatchTakenOver,
            DrawOffered,
            DrawRejected,
            DrawOfferExpired,
            SanctionApplied,
        };
        return Array.Exists(handlers, handler => handler is not null);
    }
}
