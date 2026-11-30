using System.Runtime.Serialization;

namespace Bastion.Contracts.Profiles;

[DataContract]
public sealed class ProfileRejectedFault
{
    [DataMember]
    public ProfileRejectionReason Reason { get; set; }

    [DataMember]
    public int[]? RejectedLinkPositions { get; set; }
}
