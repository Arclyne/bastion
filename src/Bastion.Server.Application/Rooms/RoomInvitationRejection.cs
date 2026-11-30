namespace Bastion.Server.Application.Rooms;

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
