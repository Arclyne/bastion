using System.Runtime.Serialization;

namespace Bastion.Contracts.Accounts.Settings;

[DataContract]
public sealed class PasswordChangeRejectedFault
{
    [DataMember]
    public PasswordChangeRejectionReason Reason { get; set; }
}
