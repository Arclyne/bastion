using System.Runtime.Serialization;

namespace Bastion.Contracts.Profiles;

[DataContract]
public sealed class ProfileContent
{
    [DataMember]
    public byte IconId { get; set; }

    [DataMember]
    public string[]? Links { get; set; }

    [DataMember]
    public string? PhotoId { get; set; }
}
