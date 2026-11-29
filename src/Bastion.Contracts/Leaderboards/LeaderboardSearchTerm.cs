using System.Runtime.Serialization;

namespace Bastion.Contracts.Leaderboards;

[DataContract]
public sealed class LeaderboardSearchTerm
{
    [DataMember]
    public LeaderboardGameMode GameMode { get; set; }

    [DataMember]
    public string? Text { get; set; }
}
