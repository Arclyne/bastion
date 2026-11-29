using System.Runtime.Serialization;

namespace Bastion.Contracts.Registrations;

[DataContract]
public sealed class RegistrationRejectedFault
{
    [DataMember]
    public RegistrationRejectionReason Reason { get; set; }

    [DataMember]
    public RegistrationField[]? RejectedFields { get; set; }

    [DataMember]
    public string[]? NicknameSuggestions { get; set; }

    [DataMember]
    public string? CurrentTermsVersion { get; set; }
}
