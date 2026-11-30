using System.Runtime.Serialization;

namespace Bastion.Contracts.Rooms;

[DataContract]
public sealed class FriendChallenge
{
    [DataMember]
    public string? FriendCode { get; set; }

    [DataMember]
    public RoomOptions? Options { get; set; }
}
