using System.Runtime.Serialization;

namespace Bastion.Contracts.Registrations;

[DataContract]
public sealed class EmailVerificationRejectedFault
{
    [DataMember]
    public EmailVerificationRejectionReason Reason { get; set; }
}
