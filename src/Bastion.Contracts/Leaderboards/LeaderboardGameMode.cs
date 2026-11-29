using System.Runtime.Serialization;

namespace Bastion.Contracts.Leaderboards;

[DataContract]
public enum LeaderboardGameMode
{
    [EnumMember]
    Classic,

    [EnumMember]
    FourPlayers,

    [EnumMember]
    Quick,
}
