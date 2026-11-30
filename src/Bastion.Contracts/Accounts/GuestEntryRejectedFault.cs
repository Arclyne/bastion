using System.Runtime.Serialization;

namespace Bastion.Contracts.Accounts;

[DataContract]
public sealed class GuestEntryRejectedFault
{
    [DataMember]
    public int RetryAfterMinutes { get; set; }
}
