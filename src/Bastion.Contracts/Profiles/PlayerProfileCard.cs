using System.Runtime.Serialization;
using Bastion.Contracts.Friends;

namespace Bastion.Contracts.Profiles;

[DataContract]
public sealed class PlayerProfileCard
{
    [DataMember]
    public string? Nickname { get; set; }

    [DataMember]
    public byte IconId { get; set; }

    [DataMember]
    public string? PhotoId { get; set; }

    [DataMember]
    public bool IsGuest { get; set; }

    [DataMember]
    public string[]? Links { get; set; }

    [DataMember]
    public ProfileModeRecord[]? ModeRecords { get; set; }

    [DataMember]
    public PlayerRelationship Relationship { get; set; }
}
