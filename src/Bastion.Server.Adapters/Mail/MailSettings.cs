using MailKit.Security;

namespace Bastion.Server.Adapters.Mail;

public sealed class MailSettings
{
    public const string SectionName = "Mail";

    private const string DefaultSenderName = "Bastion";
    private const int DefaultSmtpPort = 587;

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

    public string SenderAddress { get; init; }

    public string SenderName { get; init; }

    public string SmtpHost { get; init; }

    public int SmtpPort { get; init; }

    public SecureSocketOptions SmtpSocketSecurity { get; init; }

    public string SmtpUserName { get; init; }

    public string SmtpPassword { get; init; }

    public string PickupFolderPath { get; init; }
}
