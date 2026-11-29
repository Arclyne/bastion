using System.Runtime.Serialization;

namespace Bastion.Contracts.Registrations;

[DataContract]
public enum RegistrationField
{
    [EnumMember]
    PreferredLanguage,

    [EnumMember]
    BirthDate,

    [EnumMember]
    Nickname,

    [EnumMember]
    Email,

    [EnumMember]
    Password,

    [EnumMember]
    TermsLanguage,
}
