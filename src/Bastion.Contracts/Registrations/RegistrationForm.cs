using System;
using System.Runtime.Serialization;

namespace Bastion.Contracts.Registrations;

[DataContract]
public sealed class RegistrationForm
{
    [DataMember]
    public string? Nickname { get; set; }

    [DataMember]
    public string? Email { get; set; }

    [DataMember]
    public string? Password { get; set; }

    [DataMember]
    public DateTime? BirthDate { get; set; }

    [DataMember]
    public string? PreferredLanguage { get; set; }

    [DataMember]
    public string? TermsVersion { get; set; }

    [DataMember]
    public string? TermsLanguage { get; set; }
}
