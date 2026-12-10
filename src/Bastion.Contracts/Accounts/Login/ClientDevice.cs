using System.Runtime.Serialization;

namespace Bastion.Contracts.Accounts.Login;

[DataContract]
public sealed class ClientDevice
{
    [DataMember]
    public string? DeviceFingerprint { get; set; }

    [DataMember]
    public string? ClientVersion { get; set; }
}
