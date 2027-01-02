using System.Runtime.Serialization;

namespace Bastion.Contracts.Notifications.Rooms;

[DataContract]
public enum RoomInvitationEndReason
{
    [EnumMember]
    Declined,

    [EnumMember]
    Expired,

    [EnumMember]
    Withdrawn,

    [EnumMember]
    Accepted,
}
