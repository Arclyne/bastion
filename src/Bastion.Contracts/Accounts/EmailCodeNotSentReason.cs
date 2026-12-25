using System.Runtime.Serialization;

namespace Bastion.Contracts.Accounts;

[DataContract]
public enum EmailCodeNotSentReason
{
    [EnumMember]
    TooSoon,

    [EnumMember]
    DeliveryFailed,
}
