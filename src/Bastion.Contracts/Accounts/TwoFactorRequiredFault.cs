using System;
using System.Runtime.Serialization;

namespace Bastion.Contracts.Accounts;

[DataContract]
public sealed class TwoFactorRequiredFault
{
    [DataMember]
    public string? VerificationToken { get; set; }

    [DataMember]
    public DateTime ExpiresAt { get; set; }
}
