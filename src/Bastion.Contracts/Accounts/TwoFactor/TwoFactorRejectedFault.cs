using System.Runtime.Serialization;

namespace Bastion.Contracts.Accounts.TwoFactor;

[DataContract]
public sealed class TwoFactorRejectedFault
{
    [DataMember]
    public TwoFactorRejectionReason Reason { get; set; }

    [DataMember]
    public int RemainingAttempts { get; set; }
}
