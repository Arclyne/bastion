using System.Runtime.Serialization;

namespace Bastion.Contracts.Rooms;

[DataContract]
public enum RoomInvitationRejectionReason
{
    [EnumMember]
    GuestAccount,

    [EnumMember]
    NotFriends,

    [EnumMember]
    FriendOffline,

    [EnumMember]
    FriendInMatch,

    [EnumMember]
    FriendSearchingMatch,

    [EnumMember]
    FriendInRoom,

    [EnumMember]
    AlreadyInvited,

    [EnumMember]
    NoLongerValid,
}
