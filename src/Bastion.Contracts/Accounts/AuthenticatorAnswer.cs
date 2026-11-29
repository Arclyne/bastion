using System.Runtime.Serialization;

namespace Bastion.Contracts.Accounts;

[DataContract]
public sealed class AuthenticatorAnswer
{
    [DataMember]
    public string? VerificationToken { get; set; }

    [DataMember]
    public string? AuthenticatorCode { get; set; }
}
