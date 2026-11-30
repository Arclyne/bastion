using System.Runtime.Serialization;

namespace Bastion.Contracts.MatchHistory;

[DataContract]
public enum MatchHistoryModeFilter
{
    [EnumMember]
    Any,

    [EnumMember]
    Classic,

    [EnumMember]
    FourPlayers,

    [EnumMember]
    Quick,
}
