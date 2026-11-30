using System.Runtime.Serialization;

namespace Bastion.Contracts.MatchHistory;

[DataContract]
public sealed class MatchHistoryRejectedFault
{
    [DataMember]
    public MatchHistoryRejectionReason Reason { get; set; }
}
