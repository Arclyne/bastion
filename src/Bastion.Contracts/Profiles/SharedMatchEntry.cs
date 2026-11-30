using System;
using System.Runtime.Serialization;
using Bastion.Contracts.Leaderboards;
using Bastion.Contracts.Matches;

namespace Bastion.Contracts.Profiles;

[DataContract]
public sealed class SharedMatchEntry
{
    [DataMember]
    public LeaderboardGameMode GameMode { get; set; }

    [DataMember]
    public MatchEndReason EndReason { get; set; }

    [DataMember]
    public DateTime EndedAt { get; set; }

    [DataMember]
    public HeadToHeadResult Result { get; set; }
}
