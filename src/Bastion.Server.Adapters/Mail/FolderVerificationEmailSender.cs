using System;
using System.Globalization;
using System.IO;
using Bastion.Server.Application.Registrations;
using MimeKit;

namespace Bastion.Server.Adapters.Mail;

public sealed class FolderVerificationEmailSender : IVerificationEmailSender
{
    private const string FileExtension = ".eml";
    private const string FileIdFormat = "N";
    private const string UnusableAddressMessage = "The verification email has an address the mail library cannot use.";
    private const string SaveFailureMessage = "The verification email could not be saved in the pickup folder.";

    private readonly string _pickupFolderPath;
    private readonly VerificationEmailComposer _composer;

    public FolderVerificationEmailSender(string pickupFolderPath, VerificationEmailComposer composer)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pickupFolderPath);
        ArgumentNullException.ThrowIfNull(composer);

        _pickupFolderPath = pickupFolderPath;
        _composer = composer;
    }

    public void Send(VerificationEmail verificationEmail)
    {
        ArgumentNullException.ThrowIfNull(verificationEmail);

        string filePath = CreateFilePath();
        try
        {
            using MimeMessage message = _composer.Compose(verificationEmail);
            Directory.CreateDirectory(_pickupFolderPath);
            message.WriteTo(filePath);
        }
        catch (ParseException ex)
        {
            throw new VerificationEmailException(UnusableAddressMessage, ex);
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new VerificationEmailException(SaveFailureMessage, ex);
        }
        catch (IOException ex)
        {
            throw new VerificationEmailException(SaveFailureMessage, ex);
        }
    }

    private string CreateFilePath()
    {
        var fileId = Guid.NewGuid();
        string fileIdText = fileId.ToString(FileIdFormat, CultureInfo.InvariantCulture);
        string fileName = fileIdText + FileExtension;
        return Path.Combine(_pickupFolderPath, fileName);
    }
}
