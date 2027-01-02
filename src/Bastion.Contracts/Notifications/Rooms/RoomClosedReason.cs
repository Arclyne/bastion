using System.Runtime.Serialization;

namespace Bastion.Contracts.Notifications.Rooms;

[DataContract]
public enum RoomClosedReason
{
    [EnumMember]
    HostLeft,

    [EnumMember]
    Kicked,

    [EnumMember]
    Idle,
}
