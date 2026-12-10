using System.ComponentModel.DataAnnotations;

namespace Bastion.Server.Host;

public sealed class SecuritySettings
{
    public const string SectionName = "Security";

    public SecuritySettings()
    {
        TwoFactorKey = string.Empty;
        VerificationCodeKey = string.Empty;
    }

    [Required]
    [Base64String]
    public string TwoFactorKey { get; init; }

    [Required]
    [Base64String]
    public string VerificationCodeKey { get; init; }
}
