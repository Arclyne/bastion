namespace Bastion.Server.Application.Rooms.Invitations;

public enum RoomInvitationRejection
{
    NotFriends,
    FriendOffline,
    FriendInMatch,
    FriendSearchingMatch,
    FriendInRoom,
    AlreadyInvited,
    NoLongerValid,
}
