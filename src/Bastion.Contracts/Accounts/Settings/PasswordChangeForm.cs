using System.Runtime.Serialization;

namespace Bastion.Contracts.Accounts.Settings;

[DataContract]
public sealed class PasswordChangeForm
{
    [DataMember]
    public string? CurrentPassword { get; set; }

    [DataMember]
    public string? NewPassword { get; set; }
}
