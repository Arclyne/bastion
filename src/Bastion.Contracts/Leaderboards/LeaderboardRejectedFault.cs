using System.Runtime.Serialization;

namespace Bastion.Contracts.Leaderboards;

[DataContract]
public sealed class LeaderboardRejectedFault
{
    [DataMember]
    public LeaderboardRejectionReason Reason { get; set; }
}
