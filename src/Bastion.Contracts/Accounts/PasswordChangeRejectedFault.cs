using System.Runtime.Serialization;

namespace Bastion.Contracts.Accounts;

[DataContract]
public sealed class PasswordChangeRejectedFault
{
    [DataMember]
    public PasswordChangeRejectionReason Reason { get; set; }
}
