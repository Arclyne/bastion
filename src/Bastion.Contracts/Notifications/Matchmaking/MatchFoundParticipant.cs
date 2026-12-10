using System.Runtime.Serialization;

namespace Bastion.Contracts.Notifications.Matchmaking;

[DataContract]
public sealed class MatchFoundParticipant
{
    [DataMember]
    public string? Nickname { get; set; }

    [DataMember]
    public short? EloRating { get; set; }

    [DataMember]
    public byte TurnOrder { get; set; }

    [DataMember]
    public byte IconId { get; set; }

    [DataMember]
    public string? PhotoId { get; set; }
}
