using System.Runtime.Serialization;

namespace Bastion.Contracts.MatchHistory;

[DataContract]
public sealed class MatchHistoryPage
{
    [DataMember]
    public MatchHistoryEntry[]? Entries { get; set; }

    [DataMember]
    public int PageIndex { get; set; }

    [DataMember]
    public int PageCount { get; set; }
}
