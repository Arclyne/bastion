using System.Runtime.Serialization;

namespace Bastion.Contracts.Notifications.Matches;

[DataContract]
public sealed class DrawOfferExpiredNotification : Notification
{
    [DataMember]
    public int MatchId { get; set; }
}
