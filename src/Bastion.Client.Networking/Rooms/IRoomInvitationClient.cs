using System;
using Bastion.Client.Networking.Notifications.Rooms;

namespace Bastion.Client.Networking.Rooms;

public interface IRoomInvitationClient
{
    event EventHandler<RoomInvitationReceivedEventArgs>? InvitationReceived;

    event EventHandler<RoomInvitationEndedEventArgs>? InvitationEnded;

    PrivateRoom InviteFriend(string sessionToken, string friendCode, PrivateRoomOptions options);

    PrivateRoom AcceptInvitation(string sessionToken, string hostNickname);

    void DeclineInvitation(string sessionToken, string hostNickname);
}
