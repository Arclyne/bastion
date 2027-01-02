using System;
using System.Globalization;
using System.Resources;
using Bastion.Domain.Accounts;
using Bastion.Server.Application.Mail;
using MimeKit;
using MimeKit.Text;

namespace Bastion.Server.Adapters.Mail;

public sealed class VerificationEmailComposer
{
    private const string TextsResourceName = "Bastion.Server.Adapters.Mail.VerificationEmailTexts";
    private const string SubjectKey = "Subject";
    private const string BodyFormatKey = "BodyFormat";
    private const string RegistrationKeyPrefix = "";
    private const string LogInKeyPrefix = "Login";
    private const string RemovalKeyPrefix = "Removal";
    private const string RemovedNoticeKeyPrefix = "RemovedNotice";
    private const string PasswordChangedNoticeKeyPrefix = "PasswordChangedNotice";
    private const string EnabledNoticeKeyPrefix = "EnabledNotice";

    private static readonly ResourceManager _emailTexts = new(
        TextsResourceName,
        typeof(VerificationEmailComposer).Assembly);

    private readonly string _senderName;
    private readonly string _senderAddress;

    public VerificationEmailComposer(string senderName, string senderAddress)
    {
        ArgumentNullException.ThrowIfNull(senderName);
        ArgumentException.ThrowIfNullOrWhiteSpace(senderAddress);

        var validatedSender = new MailboxAddress(senderName, senderAddress);
        _senderName = senderName;
        _senderAddress = validatedSender.Address;
    }

    public MimeMessage Compose(VerificationEmail verificationEmail)
    {
        ArgumentNullException.ThrowIfNull(verificationEmail);

        var culture = CultureInfo.GetCultureInfo(verificationEmail.Language);
        string keyPrefix = SelectKeyPrefix(verificationEmail.Kind);
        string subject = ReadText(keyPrefix + SubjectKey, culture);
        string bodyFormat = ReadText(keyPrefix + BodyFormatKey, culture);
        double validityHours = VerificationCodePolicy.RegistrationValidity.TotalHours;
        string body = string.Format(
            culture,
            bodyFormat,
            verificationEmail.Nickname,
            verificationEmail.Code,
            validityHours);
        var sender = new MailboxAddress(_senderName, _senderAddress);
        var recipient = new MailboxAddress(verificationEmail.Nickname, verificationEmail.Recipient);
        var textPart = new TextPart(TextFormat.Plain)
        {
            Text = body,
        };
        var message = new MimeMessage();
        message.From.Add(sender);
        message.To.Add(recipient);
        message.Subject = subject;
        message.Body = textPart;
        return message;
    }

    private static string SelectKeyPrefix(VerificationEmailKind kind)
    {
        return kind switch
        {
            VerificationEmailKind.Registration => RegistrationKeyPrefix,
            VerificationEmailKind.LogIn => LogInKeyPrefix,
            VerificationEmailKind.TwoFactorRemoval => RemovalKeyPrefix,
            VerificationEmailKind.TwoFactorRemovedNotice => RemovedNoticeKeyPrefix,
            VerificationEmailKind.PasswordChangedNotice => PasswordChangedNoticeKeyPrefix,
            VerificationEmailKind.TwoFactorEnabledNotice => EnabledNoticeKeyPrefix,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unsupported verification email kind."),
        };
    }

    private static string ReadText(string key, CultureInfo culture)
    {
        return _emailTexts.GetString(key, culture)
            ?? throw new InvalidOperationException($"The verification email has no text for this key. Key={key}");
    }
}
