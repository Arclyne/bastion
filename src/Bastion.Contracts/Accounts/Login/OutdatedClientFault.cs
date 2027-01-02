using System.Runtime.Serialization;

namespace Bastion.Contracts.Accounts.Login;

[DataContract]
public sealed class OutdatedClientFault
{
    [DataMember]
    public string? MinimumVersion { get; set; }
}
