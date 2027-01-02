using System.Runtime.Serialization;

namespace Bastion.Contracts.Accounts;

[DataContract]
public sealed class EmailCodeNotSentFault
{
    [DataMember]
    public EmailCodeNotSentReason Reason { get; set; }

    [DataMember]
    public int RetryAfterSeconds { get; set; }
}
