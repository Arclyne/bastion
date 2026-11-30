using System.Runtime.Serialization;

namespace Bastion.Contracts.MatchHistory;

[DataContract]
public enum MatchHistoryRejectionReason
{
    [EnumMember]
    InvalidSelection,

    [EnumMember]
    GuestAccount,
}
