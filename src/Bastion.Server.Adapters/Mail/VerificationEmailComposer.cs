using System;
using System.Globalization;
using System.Resources;
using Bastion.Domain.Accounts;
using Bastion.Server.Application.Registrations;
using MimeKit;
using MimeKit.Text;

namespace Bastion.Server.Adapters.Mail;

public sealed class VerificationEmailComposer
{
    private const string TextsResourceName = "Bastion.Server.Adapters.Mail.VerificationEmailTexts";
    private const string SubjectKey = "Subject";
    private const string BodyFormatKey = "BodyFormat";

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
        string subject = ReadText(SubjectKey, culture);
        string bodyFormat = ReadText(BodyFormatKey, culture);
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

    private static string ReadText(string key, CultureInfo culture)
    {
        string? text = _emailTexts.GetString(key, culture);
        if (text is null)
        {
            throw new InvalidOperationException($"The verification email has no text for this key. Key={key}");
        }

        return text;
    }
}
