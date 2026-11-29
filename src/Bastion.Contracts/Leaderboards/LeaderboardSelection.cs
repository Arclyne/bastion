using System.Runtime.Serialization;

namespace Bastion.Contracts.Leaderboards;

[DataContract]
public sealed class LeaderboardSelection
{
    [DataMember]
    public LeaderboardGameMode GameMode { get; set; }

    [DataMember]
    public LeaderboardScope Scope { get; set; }

    [DataMember]
    public int PageIndex { get; set; }
}
