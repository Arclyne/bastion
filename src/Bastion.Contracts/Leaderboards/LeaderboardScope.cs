using System.Runtime.Serialization;

namespace Bastion.Contracts.Leaderboards;

[DataContract]
public enum LeaderboardScope
{
    [EnumMember]
    Global,

    [EnumMember]
    Friends,
}
