using System;
using System.Runtime.Serialization;

namespace Bastion.Contracts.Accounts.TwoFactor;

[DataContract]
public sealed class TwoFactorSetup
{
    [DataMember]
    public string? SetupUri { get; set; }

    [DataMember]
    public string? ManualEntryKey { get; set; }

    [DataMember]
    public string? VerificationToken { get; set; }

    [DataMember]
    public DateTime ExpiresAt { get; set; }
}
