using System.Runtime.Serialization;

namespace Bastion.Contracts.Leaderboards;

[DataContract]
public enum LeaderboardRejectionReason
{
    [EnumMember]
    GuestAccount,

    [EnumMember]
    MissingQuery,

    [EnumMember]
    GameModeUnavailable,
}
