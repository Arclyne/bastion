using System.Runtime.Serialization;
using Bastion.Contracts.Rooms;

namespace Bastion.Contracts.Notifications.Rooms;

[DataContract]
public sealed class RoomInvitationNotification : Notification
{
    [DataMember]
    public string? HostNickname { get; set; }

    [DataMember]
    public RoomOptions? Options { get; set; }

    [DataMember]
    public int RemainingSeconds { get; set; }
}
