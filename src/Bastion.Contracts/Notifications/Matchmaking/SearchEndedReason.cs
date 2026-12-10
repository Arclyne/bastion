using System.Runtime.Serialization;

namespace Bastion.Contracts.Notifications.Matchmaking;

[DataContract]
public enum SearchEndedReason
{
    [EnumMember]
    Cancelled,

    [EnumMember]
    PresenceExpired,

    [EnumMember]
    MatchCreationFailed,
}
