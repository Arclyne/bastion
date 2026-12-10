using System.Runtime.Serialization;

namespace Bastion.Contracts.Rooms;

[DataContract]
public sealed class RoomInviteeState
{
    [DataMember]
    public string? Nickname { get; set; }

    [DataMember]
    public int RemainingSeconds { get; set; }

    [DataMember]
    public byte IconId { get; set; }

    [DataMember]
    public string? PhotoId { get; set; }
}
