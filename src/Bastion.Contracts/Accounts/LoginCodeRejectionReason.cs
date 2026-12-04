using System.Runtime.Serialization;

namespace Bastion.Contracts.Accounts;

[DataContract]
public enum LoginCodeRejectionReason
{
    [EnumMember]
    WrongCode,

    [EnumMember]
    AttemptsExhausted,

    [EnumMember]
    CodeAlreadyUsed,
}
