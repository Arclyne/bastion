using System.Runtime.Serialization;

namespace Bastion.Contracts.Reports;

[DataContract]
public enum PlayerReportReason
{
    [EnumMember]
    OffensiveLanguage,

    [EnumMember]
    Harassment,

    [EnumMember]
    InappropriateName,

    [EnumMember]
    Cheating,

    [EnumMember]
    UnsportsmanlikeConduct,
}
