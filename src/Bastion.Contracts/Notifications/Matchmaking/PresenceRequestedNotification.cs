using System;
using System.Runtime.Serialization;

namespace Bastion.Contracts.Notifications.Matchmaking;

[DataContract]
public sealed class PresenceRequestedNotification : Notification
{
    [DataMember]
    public DateTime Deadline { get; set; }
}
