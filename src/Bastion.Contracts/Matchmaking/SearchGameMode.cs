using System.Runtime.Serialization;

namespace Bastion.Contracts.Matchmaking;

[DataContract]
public enum SearchGameMode
{
    [EnumMember]
    Classic,

    [EnumMember]
    FourPlayers,

    [EnumMember]
    Quick,
}
