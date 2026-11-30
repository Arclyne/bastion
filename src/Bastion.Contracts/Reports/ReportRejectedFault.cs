using System.Runtime.Serialization;

namespace Bastion.Contracts.Reports;

[DataContract]
public sealed class ReportRejectedFault
{
    [DataMember]
    public ReportRejectionReason Reason { get; set; }

    [DataMember]
    public int RemainingWaitMinutes { get; set; }
}
