using System;
using Bastion.Client.Networking.Registrations;
using Bastion.Contracts.Registrations;
using Xunit;
using ClientCodeDelivery = Bastion.Client.Networking.Registrations.VerificationCodeDelivery;
using ContractCodeDelivery = Bastion.Contracts.Registrations.VerificationCodeDelivery;
using ContractNicknameAvailability = Bastion.Contracts.Registrations.NicknameAvailability;
using FormSummary = (
    string? Nickname,
    string? Email,
    string? Password,
    string? PreferredLanguage,
    string? TermsVersion,
    string? TermsLanguage);

namespace Bastion.Client.Tests.Registrations;

public sealed class TestRegistrationContractTranslator
{
    private const string Nickname = "marta_muros";
    private const string Email = "marta@example.com";
    private const string Password = "High-Tower9";
    private const string SpanishLanguage = "es-MX";
    private const string EnglishLanguage = "en-US";
    private const string TermsVersion = "2026.1";
    private const string CurrentTermsVersion = "2026.2";
    private const string FirstSuggestion = "marta_muros1";
    private const string SecondSuggestion = "marta_muros2";
    private const ContractCodeDelivery UnknownDelivery = (ContractCodeDelivery)99;
    private const RegistrationField UnknownField = (RegistrationField)99;
    private const ContractNicknameAvailability UnknownAvailability = (ContractNicknameAvailability)99;

    private static readonly DateOnly _birthDate = new(2010, 6, 15);
    private static readonly DateTime _birthDateAtMidnight = new(2010, 6, 15);
    private static readonly string[] _suggestions = [FirstSuggestion, SecondSuggestion];

    private static readonly RegistrationField[] _contractFields =
        [RegistrationField.Email, RegistrationField.BirthDate];

    private static readonly AnswerField[] _answerFields = [AnswerField.Email, AnswerField.BirthDate];

    public static TheoryData<ContractNicknameAvailability> Availabilities =>
        EnumTheoryData.ListAllValues<ContractNicknameAvailability>();

    [Theory]
    [MemberData(nameof(Availabilities))]
    public void ToCheck_Availability_ReturnsSameAvailability(ContractNicknameAvailability availability)
    {
        var result = new NicknameCheckResult { Availability = availability };

        NicknameCheck check = RegistrationContractTranslator.ToCheck(result);

        Assert.Equal(availability.ToString(), check.Availability.ToString());
    }

    [Fact]
    public void ToCheck_InUseWithSuggestions_ReturnsSameSuggestions()
    {
        var result = new NicknameCheckResult
        {
            Availability = ContractNicknameAvailability.InUse,
            Suggestions = _suggestions,
        };

        NicknameCheck check = RegistrationContractTranslator.ToCheck(result);

        Assert.Equal(_suggestions, check.Suggestions);
    }

    [Fact]
    public void ToCheck_NoSuggestions_ReturnsEmptySuggestions()
    {
        var result = new NicknameCheckResult { Availability = ContractNicknameAvailability.Available };

        NicknameCheck check = RegistrationContractTranslator.ToCheck(result);

        Assert.Empty(check.Suggestions);
    }

    [Fact]
    public void ToCheck_UnknownAvailability_ThrowsArgumentOutOfRangeException()
    {
        var result = new NicknameCheckResult { Availability = UnknownAvailability };

        Action toCheck = () => RegistrationContractTranslator.ToCheck(result);

        Assert.Throws<ArgumentOutOfRangeException>(toCheck);
    }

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
    public void ToForm_AnyRegistration_SendsSameAnswers()
    {
        AccountRegistration registration = CreateRegistration(Nickname, Email);
        FormSummary expectedForm = (Nickname, Email, Password, SpanishLanguage, TermsVersion, EnglishLanguage);

        RegistrationForm form = RegistrationContractTranslator.ToForm(registration);

        Assert.Equal(expectedForm, SummarizeForm(form));
    }

    [Fact]
    public void ToDelivery_UnknownDelivery_ThrowsArgumentOutOfRange()
    {
        Action toDelivery = () => RegistrationContractTranslator.ToDelivery(UnknownDelivery);

        Assert.Throws<ArgumentOutOfRangeException>(toDelivery);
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

    [Theory]
    [InlineData(RegistrationField.PreferredLanguage, AnswerField.PreferredLanguage)]
    [InlineData(RegistrationField.BirthDate, AnswerField.BirthDate)]
    [InlineData(RegistrationField.Nickname, AnswerField.Nickname)]
    [InlineData(RegistrationField.Email, AnswerField.Email)]
    [InlineData(RegistrationField.Password, AnswerField.Password)]
    [InlineData(RegistrationField.TermsLanguage, AnswerField.TermsLanguage)]
    public void ToRejection_AnyRejectedField_TranslatesSameField(RegistrationField field, AnswerField expected)
    {
        var fault = new RegistrationRejectedFault
        {
            Reason = RegistrationRejectionReason.InvalidData,
            RejectedFields = [field],
        };

        RegistrationRejection rejection = RegistrationContractTranslator.ToRejection(fault);

        Assert.Equal([expected], rejection.RejectedFields);
    }

    [Fact]
    public void ToRejection_UnknownRejectedField_ThrowsArgumentOutOfRange()
    {
        var fault = new RegistrationRejectedFault
        {
            Reason = RegistrationRejectionReason.InvalidData,
            RejectedFields = [UnknownField],
        };
        Action toRejection = () => RegistrationContractTranslator.ToRejection(fault);

        Assert.Throws<ArgumentOutOfRangeException>(toRejection);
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
    public void ToRejection_FaultWithoutSuggestions_HasNoSuggestions()
    {
        var fault = new RegistrationRejectedFault
        {
            Reason = RegistrationRejectionReason.NicknameInUse,
        };

        RegistrationRejection rejection = RegistrationContractTranslator.ToRejection(fault);

        Assert.Empty(rejection.NicknameSuggestions);
    }

    [Fact]
    public void ToRejection_FaultWithoutTermsVersion_HasEmptyTermsVersion()
    {
        var fault = new RegistrationRejectedFault
        {
            Reason = RegistrationRejectionReason.OutdatedTerms,
        };

        RegistrationRejection rejection = RegistrationContractTranslator.ToRejection(fault);

        Assert.Equal(string.Empty, rejection.CurrentTermsVersion);
    }

    private static FormSummary SummarizeForm(RegistrationForm form)
    {
        return (
            form.Nickname,
            form.Email,
            form.Password,
            form.PreferredLanguage,
            form.TermsVersion,
            form.TermsLanguage);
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
            TermsLanguage = EnglishLanguage,
        };
    }
}
