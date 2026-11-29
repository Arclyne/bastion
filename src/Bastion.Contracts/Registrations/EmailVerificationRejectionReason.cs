using System.Runtime.Serialization;

namespace Bastion.Contracts.Registrations;

[DataContract]
public enum EmailVerificationRejectionReason
{
    [EnumMember]
    Invalid,

    [EnumMember]
    Expired,
}
