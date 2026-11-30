using System.Runtime.Serialization;

namespace Bastion.Contracts.MatchHistory;

[DataContract]
public sealed class MatchHistorySelection
{
    [DataMember]
    public MatchHistoryModeFilter GameMode { get; set; }

    [DataMember]
    public MatchHistoryEndFilter EndReason { get; set; }

    [DataMember]
    public int PageIndex { get; set; }
}
