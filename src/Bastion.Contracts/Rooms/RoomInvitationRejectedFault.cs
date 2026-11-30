using System.Runtime.Serialization;

namespace Bastion.Contracts.Rooms;

[DataContract]
public sealed class RoomInvitationRejectedFault
{
    [DataMember]
    public RoomInvitationRejectionReason Reason { get; set; }

    [DataMember]
    public int RemainingSeconds { get; set; }
}
