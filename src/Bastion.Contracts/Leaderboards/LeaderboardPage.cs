using System.Runtime.Serialization;

namespace Bastion.Contracts.Leaderboards;

[DataContract]
public sealed class LeaderboardPage
{
    [DataMember]
    public LeaderboardEntry[]? Entries { get; set; }

    [DataMember]
    public int PageIndex { get; set; }

    [DataMember]
    public int PageCount { get; set; }

    [DataMember]
    public int QualifiedPlayerCount { get; set; }

    [DataMember]
    public LeaderboardEntry? OwnEntry { get; set; }
}
