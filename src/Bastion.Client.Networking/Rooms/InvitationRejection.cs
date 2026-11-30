namespace Bastion.Client.Networking.Rooms;

public enum InvitationRejection
{
    GuestAccount,
    NotFriends,
    FriendOffline,
    FriendInMatch,
    FriendSearchingMatch,
    FriendInRoom,
    AlreadyInvited,
    NoLongerValid,
}
