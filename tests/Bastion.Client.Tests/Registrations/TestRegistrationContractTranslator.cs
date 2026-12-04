using System;
using Bastion.Client.Networking.Registrations;
using Bastion.Contracts.Registrations;
using Xunit;
using ClientCodeDelivery = Bastion.Client.Networking.Registrations.VerificationCodeDelivery;
using ContractCodeDelivery = Bastion.Contracts.Registrations.VerificationCodeDelivery;

namespace Bastion.Client.Tests.Registrations;

public sealed class TestRegistrationContractTranslator
{
    private const string Nickname = "marta_muros";
    private const string Email = "marta@example.com";
    private const string Password = "High-Tower9";
    private const string SpanishLanguage = "es-MX";
    private const string TermsVersion = "2026.1";
    private const string CurrentTermsVersion = "2026.2";
    private const string FirstSuggestion = "marta_muros1";
    private const string SecondSuggestion = "marta_muros2";

    private static readonly DateOnly _birthDate = new DateOnly(2010, 6, 15);
    private static readonly DateTime _birthDateAtMidnight = new DateTime(2010, 6, 15);
    private static readonly string[] _suggestions = [FirstSuggestion, SecondSuggestion];

    private static readonly RegistrationField[] _contractFields =
        [RegistrationField.Email, RegistrationField.BirthDate];

    private static readonly AnswerField[] _answerFields = [AnswerField.Email, AnswerField.BirthDate];

    [Fact]
    public void ToForm_AnyBirthDate_SendsMidnight()
    {
        AccountRegistration registration = CreateRegistration(Nickname, Email);

        RegistrationForm form = RegistrationContractTranslator.ToForm(registration);

        Assert.Equal(_birthDateAtMidnight, form.BirthDate);
    }

    [Fact]
    public void ToForm_BirthDate_SendsUnspecifiedKind()
    {
        AccountRegistration registration = CreateRegistration(Nickname, Email);

        RegistrationForm form = RegistrationContractTranslator.ToForm(registration);

        Assert.Equal(DateTimeKind.Unspecified, form.BirthDate?.Kind);
    }

    [Theory]
    [InlineData("rival_one")]
    [InlineData("peón_ñandú")]
    public void ToForm_EnglishOrSpanishNickname_SendsSameNickname(string nickname)
    {
        AccountRegistration registration = CreateRegistration(nickname, Email);

        RegistrationForm form = RegistrationContractTranslator.ToForm(registration);

        Assert.Equal(nickname, form.Nickname);
    }

    [Theory]
    [InlineData("rival@example.com")]
    [InlineData("a.villalobos@correo-universitario.uv.mx")]
    public void ToForm_EnglishOrSpanishEmail_SendsSameEmail(string email)
    {
        AccountRegistration registration = CreateRegistration(Nickname, email);

        RegistrationForm form = RegistrationContractTranslator.ToForm(registration);

        Assert.Equal(email, form.Email);
    }

    [Fact]
    public void ToDelivery_NotSent_IsNotSent()
    {
        ClientCodeDelivery delivery = RegistrationContractTranslator.ToDelivery(ContractCodeDelivery.NotSent);

        Assert.Equal(ClientCodeDelivery.NotSent, delivery);
    }

    [Fact]
    public void ToRejection_InvalidData_TranslatesRejectedFields()
    {
        var fault = new RegistrationRejectedFault
        {
            Reason = RegistrationRejectionReason.InvalidData,
            RejectedFields = _contractFields,
        };

        RegistrationRejection rejection = RegistrationContractTranslator.ToRejection(fault);

        Assert.Equal(_answerFields, rejection.RejectedFields);
    }

    [Fact]
    public void ToRejection_NicknameInUse_KeepsSuggestions()
    {
        var fault = new RegistrationRejectedFault
        {
            Reason = RegistrationRejectionReason.NicknameInUse,
            NicknameSuggestions = _suggestions,
        };

        RegistrationRejection rejection = RegistrationContractTranslator.ToRejection(fault);

        Assert.Equal(_suggestions, rejection.NicknameSuggestions);
    }

    [Fact]
    public void ToRejection_OutdatedTerms_KeepsCurrentTermsVersion()
    {
        var fault = new RegistrationRejectedFault
        {
            Reason = RegistrationRejectionReason.OutdatedTerms,
            CurrentTermsVersion = CurrentTermsVersion,
        };

        RegistrationRejection rejection = RegistrationContractTranslator.ToRejection(fault);

        Assert.Equal(CurrentTermsVersion, rejection.CurrentTermsVersion);
    }

    [Fact]
    public void ToRejection_FaultWithoutFields_HasNoRejectedFields()
    {
        var fault = new RegistrationRejectedFault
        {
            Reason = RegistrationRejectionReason.EmailInUse,
        };

        RegistrationRejection rejection = RegistrationContractTranslator.ToRejection(fault);

        Assert.Empty(rejection.RejectedFields);
    }

    [Fact]
    public void ToVerificationRejection_Expired_IsExpired()
    {
        var rejection = RegistrationContractTranslator.ToEmailVerificationRejection(
            EmailVerificationRejectionReason.Expired);

        Assert.Equal(EmailVerificationRejection.Expired, rejection);
    }

    private static AccountRegistration CreateRegistration(string nickname, string email)
    {
        return new AccountRegistration
        {
            Nickname = nickname,
            Email = email,
            Password = Password,
            BirthDate = _birthDate,
            PreferredLanguage = SpanishLanguage,
            TermsVersion = TermsVersion,
            TermsLanguage = SpanishLanguage,
        };
    }
}
