using System;
using Bastion.Domain.Accounts;
using Bastion.Server.Application.Mail;
using Bastion.Server.Application.Tests.Accounts;
using Xunit;
using EmailSummary = (string Recipient, string Nickname, string Code, string Language);

namespace Bastion.Server.Application.Tests.Mail;

public sealed class TestVerificationEmail
{
    private const string Nickname = "marta_muros";
    private const string Email = "marta@example.com";
    private const string Code = "482913";
    private const int GuestNumber = 7;
    private const string GuestFriendCode = "GST7QK";

    private static readonly DateTime _registeredAt = new(2026, 12, 24, 18, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Create_RegisteredAccount_CopiesTheAccountData()
    {
        Account account = AccountSampleFactory.CreatePending(Nickname, Email);
        EmailSummary expected = (Email, Nickname, Code, AccountPolicy.SpanishLanguageCode);

        var email = VerificationEmail.Create(account, Code, VerificationEmailKind.LogIn);

        Assert.Equal(expected, (email.Recipient, email.Nickname, email.Code, email.Language));
    }

    [Fact]
    public void Create_AnyKind_KeepsTheKind()
    {
        Account account = AccountSampleFactory.CreatePending(Nickname, Email);

        var email = VerificationEmail.Create(account, string.Empty, VerificationEmailKind.TwoFactorRemovedNotice);

        Assert.Equal(VerificationEmailKind.TwoFactorRemovedNotice, email.Kind);
    }

    [Fact]
    public void Create_AccountWithoutEmail_ThrowsInvalidOperationException()
    {
        var guest = Account.CreateGuest(GuestNumber, GuestFriendCode, _registeredAt);

        Action create = () => VerificationEmail.Create(guest, Code, VerificationEmailKind.LogIn);

        Assert.Throws<InvalidOperationException>(create);
    }

    [Fact]
    public void Create_NullAccount_ThrowsArgumentNullException()
    {
        Action create = () => VerificationEmail.Create(null!, Code, VerificationEmailKind.LogIn);

        Assert.Throws<ArgumentNullException>("account", create);
    }

    [Fact]
    public void Create_NullCode_ThrowsArgumentNullException()
    {
        Account account = AccountSampleFactory.CreatePending(Nickname, Email);

        Action create = () => VerificationEmail.Create(account, null!, VerificationEmailKind.LogIn);

        Assert.Throws<ArgumentNullException>("code", create);
    }
}
