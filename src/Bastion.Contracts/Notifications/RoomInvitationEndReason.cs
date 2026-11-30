using System.Runtime.Serialization;

namespace Bastion.Contracts.Notifications;

[DataContract]
public enum RoomInvitationEndReason
{
    [EnumMember]
    Declined,

    [EnumMember]
    Expired,

    [EnumMember]
    Withdrawn,
}
