using System.Runtime.Serialization;

namespace Bastion.Contracts.Notifications.Matches;

[DataContract]
public sealed class DrawRejectedNotification : Notification
{
    [DataMember]
    public int MatchId { get; set; }
}
