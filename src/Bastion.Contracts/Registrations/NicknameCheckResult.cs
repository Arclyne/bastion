using System.Runtime.Serialization;

namespace Bastion.Contracts.Registrations;

[DataContract]
public sealed class NicknameCheckResult
{
    [DataMember]
    public NicknameAvailability Availability { get; set; }

    [DataMember]
    public string[]? Suggestions { get; set; }
}
