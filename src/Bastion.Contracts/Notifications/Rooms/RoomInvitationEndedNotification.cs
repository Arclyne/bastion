using System.Runtime.Serialization;

namespace Bastion.Contracts.Notifications.Rooms;

[DataContract]
public sealed class RoomInvitationEndedNotification : Notification
{
    [DataMember]
    public string? HostNickname { get; set; }

    [DataMember]
    public string? InviteeNickname { get; set; }

    [DataMember]
    public RoomInvitationEndReason Reason { get; set; }
}
