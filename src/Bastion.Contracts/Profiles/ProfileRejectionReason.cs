using System.Runtime.Serialization;

namespace Bastion.Contracts.Profiles;

[DataContract]
public enum ProfileRejectionReason
{
    [EnumMember]
    GuestAccount,

    [EnumMember]
    UnknownIcon,

    [EnumMember]
    TooManyLinks,

    [EnumMember]
    InvalidLinks,

    [EnumMember]
    PlayerNotFound,

    [EnumMember]
    InvalidPhoto,

    [EnumMember]
    NoPhoto,
}
