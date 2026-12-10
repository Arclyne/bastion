using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Net;
using MailKit.Security;

namespace Bastion.Server.Adapters.Mail;

public sealed class MailSettings : IValidatableObject
{
    public const string SectionName = "Mail";

    private const string DefaultSenderName = "Bastion";
    private const int DefaultSmtpPort = 587;
    private const int FirstSmtpPort = 1;

    public MailSettings()
    {
        DeliveryMode = MailDeliveryMode.Folder;
        SenderAddress = string.Empty;
        SenderName = DefaultSenderName;
        SmtpHost = string.Empty;
        SmtpPort = DefaultSmtpPort;
        SmtpSocketSecurity = SecureSocketOptions.StartTls;
        SmtpUserName = string.Empty;
        SmtpPassword = string.Empty;
        PickupFolderPath = string.Empty;
    }

    public MailDeliveryMode DeliveryMode { get; init; }

    [Required]
    public string SenderAddress { get; init; }

    public string SenderName { get; init; }

    public string SmtpHost { get; init; }

    [Range(FirstSmtpPort, IPEndPoint.MaxPort)]
    public int SmtpPort { get; init; }

    public SecureSocketOptions SmtpSocketSecurity { get; init; }

    public string SmtpUserName { get; init; }

    public string SmtpPassword { get; init; }

    public string PickupFolderPath { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        bool isSmtpHostMissing = DeliveryMode == MailDeliveryMode.Smtp && string.IsNullOrWhiteSpace(SmtpHost);
        if (isSmtpHostMissing)
        {
            yield return new ValidationResult("The SMTP mail mode needs an SMTP host.", [nameof(SmtpHost)]);
        }

        bool isPickupFolderMissing = DeliveryMode == MailDeliveryMode.Folder
            && string.IsNullOrWhiteSpace(PickupFolderPath);
        if (isPickupFolderMissing)
        {
            yield return new ValidationResult("The folder mail mode needs a pickup folder.", [nameof(PickupFolderPath)]);
        }
    }
}
