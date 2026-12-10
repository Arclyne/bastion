using System.Runtime.Serialization;

namespace Bastion.Contracts.Accounts.Login;

[DataContract]
public sealed class GuestEntryRejectedFault
{
    [DataMember]
    public int RetryAfterMinutes { get; set; }
}
