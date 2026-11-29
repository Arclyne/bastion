using System.Runtime.Serialization;

namespace Bastion.Contracts.Registrations;

[DataContract]
public enum RegistrationRejectionReason
{
    [EnumMember]
    InvalidData,

    [EnumMember]
    NicknameNotAllowed,

    [EnumMember]
    NicknameInUse,

    [EnumMember]
    EmailInUse,

    [EnumMember]
    OutdatedTerms,
}
