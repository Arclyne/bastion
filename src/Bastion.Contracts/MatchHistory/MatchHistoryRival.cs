using System.Runtime.Serialization;

namespace Bastion.Contracts.MatchHistory;

[DataContract]
public sealed class MatchHistoryRival
{
    [DataMember]
    public string? Nickname { get; set; }

    [DataMember]
    public string? FriendCode { get; set; }
}
