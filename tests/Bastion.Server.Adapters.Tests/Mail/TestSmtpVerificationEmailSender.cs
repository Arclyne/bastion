using System;
using System.Threading.Tasks;
using Bastion.Domain.Accounts;
using Bastion.Server.Adapters.Mail;
using Bastion.Server.Adapters.Tests.Fakes;
using Bastion.Server.Application.Mail;
using MailKit.Security;
using Xunit;

namespace Bastion.Server.Adapters.Tests.Mail;

public sealed class TestSmtpVerificationEmailSender
{
    private const string LocalHost = "127.0.0.1";
    private const string SenderName = "Bastion";
    private const string SenderAddress = "no-reply@bastion.test";
    private const string Recipient = "marta@example.com";
    private const string Nickname = "marta_muros";
    private const string Code = "482913";
    private const int OneMessage = 1;
    private const int NoDroppedConnections = 0;
    private const int TwoConnections = 2;

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task Send_ServerAcceptsWithinTwoConnections_DeliversOneMessage(int droppedConnections)
    {
        using var server = new FakeSmtpServer(droppedConnections);
        Task serving = server.ServeOneMessage();
        SmtpVerificationEmailSender sender = CreateSender(server.Port);
        VerificationEmail verificationEmail = CreateEmail();

        sender.Send(verificationEmail);
        await serving;

        Assert.Equal(OneMessage, server.ReceivedMessageCount);
    }

    [Fact]
    public void Send_ServerDropsBothConnections_ThrowsVerificationEmailException()
    {
        using var server = new FakeSmtpServer(TwoConnections);
        _ = server.ServeOneMessage();
        SmtpVerificationEmailSender sender = CreateSender(server.Port);
        VerificationEmail verificationEmail = CreateEmail();

        Action send = () => sender.Send(verificationEmail);

        Assert.Throws<VerificationEmailException>(send);
    }

    [Fact]
    public void Send_ServerClosesAfterTheMessage_DoesNotSendItAgain()
    {
        using var server = new FakeSmtpServer(NoDroppedConnections);
        server.IsClosingAfterMessage = true;
        _ = server.ServeOneMessage();
        _ = server.ServeOneMessage();
        SmtpVerificationEmailSender sender = CreateSender(server.Port);
        VerificationEmail verificationEmail = CreateEmail();
        Action send = () => sender.Send(verificationEmail);

        _ = Record.Exception(send);

        Assert.Equal(OneMessage, server.ReceivedMessageCount);
    }

    private static SmtpVerificationEmailSender CreateSender(int port)
    {
        var settings = new MailSettings
        {
            DeliveryMode = MailDeliveryMode.Smtp,
            SenderAddress = SenderAddress,
            SmtpHost = LocalHost,
            SmtpPort = port,
            SmtpSocketSecurity = SecureSocketOptions.None,
        };
        var composer = new VerificationEmailComposer(SenderName, SenderAddress);
        return new SmtpVerificationEmailSender(settings, composer);
    }

    private static VerificationEmail CreateEmail()
    {
        return new VerificationEmail
        {
            Recipient = Recipient,
            Nickname = Nickname,
            Code = Code,
            Language = AccountPolicy.SpanishLanguageCode,
            Kind = VerificationEmailKind.Registration,
        };
    }
}
