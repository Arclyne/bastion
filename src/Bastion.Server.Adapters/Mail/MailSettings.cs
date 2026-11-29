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

    public MailDeliveryMode DeliveryMode { get; set; }

    public string SenderAddress { get; set; }

    public string SenderName { get; set; }

    public string SmtpHost { get; set; }

    public int SmtpPort { get; set; }

    public SecureSocketOptions SmtpSocketSecurity { get; set; }

    public string SmtpUserName { get; set; }

    public string SmtpPassword { get; set; }

    public string PickupFolderPath { get; set; }
}
