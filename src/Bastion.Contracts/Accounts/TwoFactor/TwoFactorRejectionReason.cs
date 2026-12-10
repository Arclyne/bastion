using System.Runtime.Serialization;

namespace Bastion.Contracts.Accounts.TwoFactor;

[DataContract]
public enum TwoFactorRejectionReason
{
    [EnumMember]
    WrongCode,

    [EnumMember]
    AttemptsExhausted,

    [EnumMember]
    CodeAlreadyUsed,

    [EnumMember]
    WrongPassword,

    [EnumMember]
    AlreadyEnabled,

    [EnumMember]
    AlreadyDisabled,

    [EnumMember]
    GuestAccount,
}
