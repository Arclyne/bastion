using System;
using System.Runtime.Serialization;
using Bastion.Contracts.Leaderboards;
using Bastion.Contracts.Matches;

namespace Bastion.Contracts.MatchHistory;

[DataContract]
public sealed class MatchHistoryEntry
{
    public const byte NoPlacement = 0;

    [DataMember]
    public LeaderboardGameMode GameMode { get; set; }

    [DataMember]
    public bool IsRanked { get; set; }

    [DataMember]
    public ParticipationResult Result { get; set; }

    [DataMember]
    public byte Placement { get; set; }

    [DataMember]
    public MatchEndReason EndReason { get; set; }

    [DataMember]
    public short EloChange { get; set; }

    [DataMember]
    public bool HasEloChange { get; set; }

    [DataMember]
    public DateTime StartedAt { get; set; }

    [DataMember]
    public DateTime EndedAt { get; set; }

    [DataMember]
    public MatchHistoryRival[]? Rivals { get; set; }
}
