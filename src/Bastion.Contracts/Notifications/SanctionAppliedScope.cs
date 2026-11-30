using System.Runtime.Serialization;

namespace Bastion.Contracts.Notifications;

[DataContract]
public enum SanctionAppliedScope
{
    [EnumMember]
    Chat,

    [EnumMember]
    Account,
}
