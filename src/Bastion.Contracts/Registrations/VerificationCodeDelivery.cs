using System.Runtime.Serialization;

namespace Bastion.Contracts.Registrations;

[DataContract]
public enum VerificationCodeDelivery
{
    [EnumMember]
    Sent,

    [EnumMember]
    NotSent,
}
