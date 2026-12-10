using System.Runtime.Serialization;

namespace Bastion.Contracts.Accounts.Settings;

[DataContract]
public enum PasswordChangeRejectionReason
{
    [EnumMember]
    WrongPassword,

    [EnumMember]
    SamePassword,

    [EnumMember]
    PolicyNotMet,

    [EnumMember]
    GuestAccount,
}
