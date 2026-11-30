using System.Runtime.Serialization;
using Bastion.Contracts.Leaderboards;

namespace Bastion.Contracts.Profiles;

[DataContract]
public sealed class ProfileModeRecord
{
    [DataMember]
    public LeaderboardGameMode GameMode { get; set; }

    [DataMember]
    public short EloRating { get; set; }

    [DataMember]
    public int MatchesPlayed { get; set; }

    [DataMember]
    public int MatchesWon { get; set; }

    [DataMember]
    public int MatchesLost { get; set; }
}
