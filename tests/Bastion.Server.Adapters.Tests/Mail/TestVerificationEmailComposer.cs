using System;
using System.Linq;
using Bastion.Domain.Accounts;
using Bastion.Server.Adapters.Mail;
using Bastion.Server.Application.Mail;
using MimeKit;
using Xunit;

namespace Bastion.Server.Adapters.Tests.Mail;

public sealed class TestVerificationEmailComposer
{
    private const string SenderName = "Bastion";
    private const string SenderAddress = "no-reply@bastion.test";
    private const string Recipient = "marta@example.com";
    private const string Nickname = "marta_muros";
    private const string Code = "482913";
    private const string English = AccountPolicy.EnglishLanguageCode;
    private const string Spanish = AccountPolicy.SpanishLanguageCode;
    private const VerificationEmailKind UnknownKind = (VerificationEmailKind)99;

    private readonly VerificationEmailComposer _composer = new(SenderName, SenderAddress);

    [Theory]
    [InlineData(VerificationEmailKind.Registration, English, "Your Bastion verification code")]
    [InlineData(VerificationEmailKind.Registration, Spanish, "Tu código de verificación de Bastion")]
    [InlineData(VerificationEmailKind.LogIn, English, "Your Bastion login code")]
    [InlineData(VerificationEmailKind.LogIn, Spanish, "Tu código para entrar a Bastion")]
    [InlineData(VerificationEmailKind.TwoFactorRemoval, English, "Your code to turn off two-step verification")]
    [InlineData(VerificationEmailKind.TwoFactorRemoval, Spanish, "Tu código para desactivar la verificación en dos pasos")]
    [InlineData(VerificationEmailKind.TwoFactorRemovedNotice, English, "Two-step verification was turned off")]
    [InlineData(
        VerificationEmailKind.TwoFactorRemovedNotice,
        Spanish,
        "Se desactivó la verificación en dos pasos de tu cuenta")]
    [InlineData(VerificationEmailKind.PasswordChangedNotice, English, "Your account password was changed")]
    [InlineData(VerificationEmailKind.PasswordChangedNotice, Spanish, "Se cambió la contraseña de tu cuenta")]
    [InlineData(VerificationEmailKind.TwoFactorEnabledNotice, English, "Two-step verification was turned on")]
    [InlineData(
        VerificationEmailKind.TwoFactorEnabledNotice,
        Spanish,
        "Se activó la verificación en dos pasos de tu cuenta")]
    public void Compose_EachKindAndLanguage_UsesItsSubject(
        VerificationEmailKind kind,
        string language,
        string expectedSubject)
    {
        VerificationEmail verificationEmail = CreateEmail(kind, language);

        MimeMessage message = _composer.Compose(verificationEmail);

        Assert.Equal(expectedSubject, message.Subject);
    }

    [Theory]
    [InlineData(VerificationEmailKind.Registration, English, "Your Bastion verification code is 482913.")]
    [InlineData(VerificationEmailKind.Registration, Spanish, "Tu código de verificación de Bastion es 482913.")]
    [InlineData(VerificationEmailKind.LogIn, English, "Your code to log in to Bastion is 482913.")]
    [InlineData(VerificationEmailKind.LogIn, Spanish, "Tu código para entrar a Bastion es 482913.")]
    [InlineData(
        VerificationEmailKind.TwoFactorRemoval,
        English,
        "Your code to turn off two-step verification in Bastion is 482913.")]
    [InlineData(
        VerificationEmailKind.TwoFactorRemoval,
        Spanish,
        "Tu código para desactivar la verificación en dos pasos de Bastion es 482913.")]
    public void Compose_EachKindAndLanguage_PutsTheCodeInItsSentence(
        VerificationEmailKind kind,
        string language,
        string expectedSentence)
    {
        VerificationEmail verificationEmail = CreateEmail(kind, language);

        MimeMessage message = _composer.Compose(verificationEmail);

        Assert.Contains(expectedSentence, message.TextBody);
    }

    [Theory]
    [InlineData(VerificationEmailKind.LogIn, English, "Hi marta_muros,")]
    [InlineData(VerificationEmailKind.LogIn, Spanish, "Hola, marta_muros:")]
    [InlineData(VerificationEmailKind.TwoFactorRemoval, English, "Hi marta_muros,")]
    [InlineData(VerificationEmailKind.TwoFactorRemoval, Spanish, "Hola, marta_muros:")]
    [InlineData(VerificationEmailKind.TwoFactorRemovedNotice, English, "Hi marta_muros,")]
    [InlineData(VerificationEmailKind.TwoFactorRemovedNotice, Spanish, "Hola, marta_muros:")]
    [InlineData(VerificationEmailKind.PasswordChangedNotice, English, "Hi marta_muros,")]
    [InlineData(VerificationEmailKind.PasswordChangedNotice, Spanish, "Hola, marta_muros:")]
    [InlineData(VerificationEmailKind.TwoFactorEnabledNotice, English, "Hi marta_muros,")]
    [InlineData(VerificationEmailKind.TwoFactorEnabledNotice, Spanish, "Hola, marta_muros:")]
    public void Compose_KindForAnActiveAccount_GreetsThePlayerByNickname(
        VerificationEmailKind kind,
        string language,
        string expectedGreeting)
    {
        VerificationEmail verificationEmail = CreateEmail(kind, language);

        MimeMessage message = _composer.Compose(verificationEmail);

        Assert.StartsWith(expectedGreeting, message.TextBody);
    }

    [Theory]
    [InlineData(VerificationEmailKind.Registration)]
    [InlineData(VerificationEmailKind.LogIn)]
    [InlineData(VerificationEmailKind.TwoFactorRemoval)]
    [InlineData(VerificationEmailKind.TwoFactorRemovedNotice)]
    [InlineData(VerificationEmailKind.PasswordChangedNotice)]
    [InlineData(VerificationEmailKind.TwoFactorEnabledNotice)]
    public void Compose_EachKind_SendsToTheRecipient(VerificationEmailKind kind)
    {
        VerificationEmail verificationEmail = CreateEmail(kind, English);

        MimeMessage message = _composer.Compose(verificationEmail);

        Assert.Equal(Recipient, message.To.Mailboxes.Single().Address);
    }

    [Theory]
    [InlineData(English, "Two-step verification was turned off for your Bastion account.")]
    [InlineData(Spanish, "Se desactivó la verificación en dos pasos de tu cuenta de Bastion.")]
    public void Compose_RemovedNotice_SaysTheSecondFactorIsOff(string language, string expectedSentence)
    {
        VerificationEmail verificationEmail = CreateEmail(VerificationEmailKind.TwoFactorRemovedNotice, language);

        MimeMessage message = _composer.Compose(verificationEmail);

        Assert.Contains(expectedSentence, message.TextBody);
    }

    [Theory]
    [InlineData(English, "The password of your Bastion account was changed.")]
    [InlineData(Spanish, "Se cambió la contraseña de tu cuenta de Bastion.")]
    public void Compose_PasswordChangedNotice_SaysThePasswordChanged(string language, string expectedSentence)
    {
        VerificationEmail verificationEmail = CreateEmail(VerificationEmailKind.PasswordChangedNotice, language);

        MimeMessage message = _composer.Compose(verificationEmail);

        Assert.Contains(expectedSentence, message.TextBody);
    }

    [Theory]
    [InlineData(English, "change your old password on the other sites where you use it.")]
    [InlineData(Spanish, "cambies tu contraseña anterior en los otros sitios donde la uses.")]
    public void Compose_PasswordChangedNotice_SuggestsChangingItElsewhere(string language, string expectedSentence)
    {
        VerificationEmail verificationEmail = CreateEmail(VerificationEmailKind.PasswordChangedNotice, language);

        MimeMessage message = _composer.Compose(verificationEmail);

        Assert.Contains(expectedSentence, message.TextBody);
    }

    [Theory]
    [InlineData(
        English,
        "log in and ask for the code by email. Then change your password and, finally, turn the verification off")]
    [InlineData(
        Spanish,
        "inicies sesión y pidas el código por correo. Después cambia tu contraseña y, por último, desactiva")]
    public void Compose_EnabledNotice_SaysWhatToDoWhenItWasSomeoneElse(string language, string expectedSentence)
    {
        VerificationEmail verificationEmail = CreateEmail(VerificationEmailKind.TwoFactorEnabledNotice, language);

        MimeMessage message = _composer.Compose(verificationEmail);

        Assert.Contains(expectedSentence, message.TextBody);
    }

    [Theory]
    [InlineData(VerificationEmailKind.TwoFactorRemovedNotice, English)]
    [InlineData(VerificationEmailKind.TwoFactorRemovedNotice, Spanish)]
    [InlineData(VerificationEmailKind.PasswordChangedNotice, English)]
    [InlineData(VerificationEmailKind.PasswordChangedNotice, Spanish)]
    [InlineData(VerificationEmailKind.TwoFactorEnabledNotice, English)]
    [InlineData(VerificationEmailKind.TwoFactorEnabledNotice, Spanish)]
    public void Compose_Notice_LeavesTheCodeOut(VerificationEmailKind notice, string language)
    {
        VerificationEmail verificationEmail = CreateEmail(notice, language);

        MimeMessage message = _composer.Compose(verificationEmail);

        Assert.DoesNotContain(Code, message.TextBody);
    }

    [Fact]
    public void Compose_UnknownKind_ThrowsArgumentOutOfRangeException()
    {
        VerificationEmail verificationEmail = CreateEmail(UnknownKind, English);

        Action compose = () => _composer.Compose(verificationEmail);

        Assert.Throws<ArgumentOutOfRangeException>(compose);
    }

    private static VerificationEmail CreateEmail(VerificationEmailKind kind, string language)
    {
        return new VerificationEmail
        {
            Recipient = Recipient,
            Nickname = Nickname,
            Code = Code,
            Language = language,
            Kind = kind,
        };
    }
}
