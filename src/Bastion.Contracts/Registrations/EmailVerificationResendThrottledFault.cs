using System.Runtime.Serialization;

namespace Bastion.Contracts.Registrations;

[DataContract]
public sealed class EmailVerificationResendThrottledFault
{
    [DataMember]
    public int RetryAfterSeconds { get; set; }
}
