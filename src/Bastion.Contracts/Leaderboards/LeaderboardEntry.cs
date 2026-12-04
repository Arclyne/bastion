using System.Runtime.Serialization;

namespace Bastion.Contracts.Leaderboards;

[DataContract]
public sealed class LeaderboardEntry
{
    public const int NoPosition = -1;

    [DataMember]
    public string? Nickname { get; set; }

    [DataMember]
    public string? FriendCode { get; set; }

    [DataMember]
    public byte IconId { get; set; }

    [DataMember]
    public string? PhotoId { get; set; }

    [DataMember]
    public int Position { get; set; }

    [DataMember]
    public short EloRating { get; set; }

    [DataMember]
    public int MatchesPlayed { get; set; }
}
