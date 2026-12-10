using System.Runtime.Serialization;

namespace Bastion.Contracts.Accounts.Login;

[DataContract]
public sealed class LoginCodeRejectedFault
{
    [DataMember]
    public LoginCodeRejectionReason Reason { get; set; }

    [DataMember]
    public int RemainingAttempts { get; set; }
}
