using System;
using Bastion.Domain.Accounts;
using Bastion.Server.Application.Mail;
using Bastion.Server.Application.Tests.Accounts;
using NSubstitute;
using Xunit;

namespace Bastion.Server.Application.Tests.Mail;

public sealed class TestAccountNoticeSender
{
    private const string Nickname = "marta_muros";
    private const string Email = "marta@example.com";

    private readonly IVerificationEmailSender _emailSender = Substitute.For<IVerificationEmailSender>();
    private readonly AccountNoticeSender _noticeSender;

    public TestAccountNoticeSender()
    {
        _noticeSender = new AccountNoticeSender(_emailSender);
    }

    [Theory]
    [InlineData(VerificationEmailKind.TwoFactorRemovedNotice)]
    [InlineData(VerificationEmailKind.PasswordChangedNotice)]
    [InlineData(VerificationEmailKind.TwoFactorEnabledNotice)]
    public void Send_Notice_CarriesNoCode(VerificationEmailKind notice)
    {
        Account account = AccountSampleFactory.CreatePending(Nickname, Email);

        _noticeSender.Send(account, notice);

        _emailSender.Received(1).Send(Arg.Is<VerificationEmail>(
            email => email.Kind == notice && email.Code.Length == 0));
    }

    [Fact]
    public void Send_EmailCannotBeDelivered_DoesNotThrow()
    {
        Account account = AccountSampleFactory.CreatePending(Nickname, Email);
        FailWith(new VerificationEmailException());
        Action sendNotice = () => _noticeSender.Send(account, VerificationEmailKind.PasswordChangedNotice);

        Exception? exception = Record.Exception(sendNotice);

        Assert.Null(exception);
    }

    [Fact]
    public void Send_UnexpectedFailure_LetsItThrough()
    {
        Account account = AccountSampleFactory.CreatePending(Nickname, Email);
        FailWith(new InvalidOperationException());

        Action sendNotice = () => _noticeSender.Send(account, VerificationEmailKind.PasswordChangedNotice);

        Assert.Throws<InvalidOperationException>(sendNotice);
    }

    private void FailWith(Exception failure)
    {
        _emailSender
            .When(emailSender => emailSender.Send(Arg.Any<VerificationEmail>()))
            .Throw(failure);
    }
}
