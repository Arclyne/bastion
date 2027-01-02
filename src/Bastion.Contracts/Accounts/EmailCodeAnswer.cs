using System.Runtime.Serialization;

namespace Bastion.Contracts.Accounts;

[DataContract]
public sealed class EmailCodeAnswer
{
    [DataMember]
    public string? VerificationToken { get; set; }

    [DataMember]
    public string? EmailCode { get; set; }
}
