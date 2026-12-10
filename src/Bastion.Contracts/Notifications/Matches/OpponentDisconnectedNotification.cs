using System.Runtime.Serialization;

namespace Bastion.Contracts.Notifications.Matches;

[DataContract]
public sealed class OpponentDisconnectedNotification : Notification
{
    [DataMember]
    public int MatchId { get; set; }

    [DataMember]
    public byte TurnOrder { get; set; }
}
