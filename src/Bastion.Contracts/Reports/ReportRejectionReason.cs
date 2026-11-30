using System.Runtime.Serialization;

namespace Bastion.Contracts.Reports;

[DataContract]
public enum ReportRejectionReason
{
    [EnumMember]
    GuestAccount,

    [EnumMember]
    InvalidTarget,

    [EnumMember]
    InvalidReason,

    [EnumMember]
    InvalidDescription,

    [EnumMember]
    Duplicate,

    [EnumMember]
    Throttled,
}
