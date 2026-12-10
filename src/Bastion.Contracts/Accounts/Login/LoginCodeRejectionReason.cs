using System.Runtime.Serialization;

namespace Bastion.Contracts.Accounts.Login;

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
