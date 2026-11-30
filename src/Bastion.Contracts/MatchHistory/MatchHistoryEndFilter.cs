using System.Runtime.Serialization;

namespace Bastion.Contracts.MatchHistory;

[DataContract]
public enum MatchHistoryEndFilter
{
    [EnumMember]
    Any,

    [EnumMember]
    Goal,

    [EnumMember]
    Timeout,

    [EnumMember]
    Draw,

    [EnumMember]
    Abandonment,
}
