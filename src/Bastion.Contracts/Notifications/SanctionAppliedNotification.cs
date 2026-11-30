using System;
using System.Runtime.Serialization;

namespace Bastion.Contracts.Notifications;

[DataContract]
public sealed class SanctionAppliedNotification : Notification
{
    [DataMember]
    public SanctionAppliedScope Scope { get; set; }

    [DataMember]
    public DateTime? EndsAt { get; set; }
}
