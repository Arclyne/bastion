using System.Runtime.Serialization;

namespace Bastion.Contracts.Matchmaking;

[DataContract]
public enum SearchRejectionReason
{
    [EnumMember]
    NotificationsUnavailable,

    [EnumMember]
    UnfinishedMatch,

    [EnumMember]
    InRoom,

    [EnumMember]
    GuestAccount,

    [EnumMember]
    InvalidOptions,
}
