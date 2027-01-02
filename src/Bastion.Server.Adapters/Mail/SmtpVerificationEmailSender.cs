using System;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using Bastion.Server.Application.Mail;
using log4net;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace Bastion.Server.Adapters.Mail;

public sealed class SmtpVerificationEmailSender : IVerificationEmailSender
{
    private const int DeliveryTimeoutMilliseconds = 10_000;
    private const string UnusableAddressMessage = "The verification email has an address the mail library cannot use.";

    private const string MissingAuthenticationMessage =
        "The mail server requires authentication, but no SMTP user name is configured.";

    private const string UnsupportedExtensionMessage =
        "The mail server does not support an extension that the mail settings require.";

    private const string HandOverFailureMessage = "The verification email could not be handed to the mail server.";

    private const string FirstConnectionFailureMessage =
        "The mail server did not accept the connection. The sender will try once more.";

    private static readonly ILog _logger = LogManager.GetLogger(typeof(SmtpVerificationEmailSender));
    private static readonly TimeSpan _deliveryDeadline = TimeSpan.FromMilliseconds(DeliveryTimeoutMilliseconds);
    private static readonly TimeSpan _reconnectionDelay = TimeSpan.FromSeconds(1);

    private readonly MailSettings _settings;
    private readonly VerificationEmailComposer _composer;

    public SmtpVerificationEmailSender(MailSettings settings, VerificationEmailComposer composer)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(composer);
        ArgumentException.ThrowIfNullOrWhiteSpace(settings.SmtpHost);

        _settings = settings;
        _composer = composer;
    }

    public void Send(VerificationEmail verificationEmail)
    {
        ArgumentNullException.ThrowIfNull(verificationEmail);

        try
        {
            using MimeMessage message = _composer.Compose(verificationEmail);
            HandToServer(message);
        }
        catch (ParseException ex)
        {
            throw new VerificationEmailException(UnusableAddressMessage, ex);
        }
        catch (SmtpCommandException ex)
        {
            throw new VerificationEmailException(
                $"The mail server rejected an SMTP command. ErrorCode={ex.ErrorCode}; StatusCode={ex.StatusCode}");
        }
        catch (ServiceNotAuthenticatedException ex)
        {
            throw new VerificationEmailException(MissingAuthenticationMessage, ex);
        }
        catch (NotSupportedException ex)
        {
            throw new VerificationEmailException(UnsupportedExtensionMessage, ex);
        }
    }

    private void HandToServer(MimeMessage message)
    {
        try
        {
            RunSmtpSession(message);
        }
        catch (ProtocolException ex)
        {
            throw new VerificationEmailException(HandOverFailureMessage, ex);
        }
        catch (AuthenticationException ex)
        {
            throw new VerificationEmailException(HandOverFailureMessage, ex);
        }
        catch (SslHandshakeException ex)
        {
            throw new VerificationEmailException(HandOverFailureMessage, ex);
        }
        catch (SocketException ex)
        {
            throw new VerificationEmailException(HandOverFailureMessage, ex);
        }
        catch (TimeoutException ex)
        {
            throw new VerificationEmailException(HandOverFailureMessage, ex);
        }
        catch (OperationCanceledException ex)
        {
            throw new VerificationEmailException(HandOverFailureMessage, ex);
        }
        catch (IOException ex)
        {
            throw new VerificationEmailException(HandOverFailureMessage, ex);
        }
    }

    private void RunSmtpSession(MimeMessage message)
    {
        using var deadline = new CancellationTokenSource(_deliveryDeadline);
        using var client = new SmtpClient();
        client.Timeout = DeliveryTimeoutMilliseconds;
        client.CheckCertificateRevocation = false;
        ConnectWithRetry(client, deadline.Token);
        if (HasSmtpUserName())
        {
            client.Authenticate(_settings.SmtpUserName, _settings.SmtpPassword, deadline.Token);
        }

        client.Send(message, deadline.Token);
        client.Disconnect(quit: true, deadline.Token);
    }

    private void ConnectWithRetry(SmtpClient client, CancellationToken deadline)
    {
        try
        {
            Connect(client, deadline);
            return;
        }
        catch (ProtocolException ex)
        {
            _logger.Warn(FirstConnectionFailureMessage, ex);
        }
        catch (SocketException ex)
        {
            _logger.Warn(FirstConnectionFailureMessage, ex);
        }
        catch (IOException ex)
        {
            _logger.Warn(FirstConnectionFailureMessage, ex);
        }

        deadline.WaitHandle.WaitOne(_reconnectionDelay);
        Connect(client, deadline);
    }

    private void Connect(SmtpClient client, CancellationToken deadline)
    {
        client.Connect(_settings.SmtpHost, _settings.SmtpPort, _settings.SmtpSocketSecurity, deadline);
    }

    private bool HasSmtpUserName()
    {
        return _settings.SmtpUserName.Length > 0;
    }
}
