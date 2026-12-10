using System;
using System.Runtime.Serialization;

namespace Bastion.Contracts.Accounts.TwoFactor;

[DataContract]
public sealed class IssuedVerification
{
    [DataMember]
    public string? VerificationToken { get; set; }

    [DataMember]
    public DateTime ExpiresAt { get; set; }
}
