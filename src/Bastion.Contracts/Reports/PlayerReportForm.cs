using System.Runtime.Serialization;

namespace Bastion.Contracts.Reports;

[DataContract]
public sealed class PlayerReportForm
{
    [DataMember]
    public string? ReportedNickname { get; set; }

    [DataMember]
    public PlayerReportReason Reason { get; set; }

    [DataMember]
    public string? Description { get; set; }

    [DataMember]
    public int? MatchId { get; set; }

    [DataMember]
    public bool IsFromRoom { get; set; }
}
