using System.Runtime.Serialization;

namespace Bastion.Contracts.Registrations;

[DataContract]
public enum NicknameAvailability
{
    [EnumMember]
    Available,

    [EnumMember]
    Invalid,

    [EnumMember]
    NotAllowed,

    [EnumMember]
    InUse,
}
