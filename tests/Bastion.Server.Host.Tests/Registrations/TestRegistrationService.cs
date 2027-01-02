using System;
using Bastion.Contracts.Accounts.Login;
using Bastion.Contracts.Registrations;
using Bastion.Domain.Accounts;
using Bastion.Domain.Auditing;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts.Login;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Friends.Search;
using Bastion.Server.Application.Registrations;
using Bastion.Server.Host.Registrations;
using Bastion.Server.Host.Tests.Fakes;
using CoreWCF;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;
using ContractNicknameAvailability = Bastion.Contracts.Registrations.NicknameAvailability;
using ContractRegistrationField = Bastion.Contracts.Registrations.RegistrationField;
using ContractRegistrationForm = Bastion.Contracts.Registrations.RegistrationForm;
using ContractVerificationCodeDelivery = Bastion.Contracts.Registrations.VerificationCodeDelivery;
using DomainNicknameAvailability = Bastion.Server.Application.Registrations.NicknameAvailability;
using DomainRegistrationField = Bastion.Server.Application.Registrations.RegistrationField;
using DomainRegistrationForm = Bastion.Server.Application.Registrations.RegistrationForm;
using DomainVerificationCodeDelivery = Bastion.Server.Application.Registrations.VerificationCodeDelivery;
using FormSummary = (string Nickname, string Email, string Password, System.DateOnly BirthDate, string PreferredLanguage, string TermsVersion, string TermsLanguage);
using RejectionSummary = (Bastion.Contracts.Registrations.RegistrationRejectionReason? Reason, Bastion.Contracts.Registrations.RegistrationField[]? RejectedFields, string[]? NicknameSuggestions, string? CurrentTermsVersion);

namespace Bastion.Server.Host.Tests.Registrations;

public sealed class TestRegistrationService
{
    private const string Nickname = "luis_quo";
    private const string Email = "luis.quo@example.com";
    private const string PaddedEmail = "  luis.quo@example.com  ";
    private const string Password = "Secret#2026";
    private const string PreferredLanguage = "es-MX";
    private const string TermsLanguage = "en";
    private const string NicknameSuggestion = "luis_quo7";
    private const string DeviceFingerprint = "test-device";
    private const string ClientVersion = "1.0.0";
    private const string MinimumVersion = "0.2.0";
    private const string CallerAddressOutsideCall = "0.0.0.0";
    private const string VerificationCode = "482915";
    private const int RetryAfterSeconds = 45;
    private const RegistrationProblem UnknownProblem = (RegistrationProblem)99;
    private const VerificationRejection UnknownVerificationRejection = (VerificationRejection)99;
    private const DomainVerificationCodeDelivery UnknownDelivery = (DomainVerificationCodeDelivery)99;
    private const DomainNicknameAvailability UnknownAvailability = (DomainNicknameAvailability)99;

    private static readonly DateTime _now = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _birthDateAtMidnight = new(2004, 5, 17, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _birthDateWithTime = new(2004, 5, 17, 9, 30, 0, DateTimeKind.Utc);
    private static readonly DateTime _localBirthDate = new(2004, 5, 17, 0, 0, 0, DateTimeKind.Local);
    private static readonly DateOnly _birthDate = new(2004, 5, 17);
    private static readonly Version _minimumVersion = new(MinimumVersion);
    private static readonly DateOnly _unusableBirthDate = DateOnly.MinValue;
    private static readonly ClientDevice _device = new()
    {
        DeviceFingerprint = DeviceFingerprint,
        ClientVersion = ClientVersion,
    };

    private static readonly ClientConnection _connection = new(
        CallerAddressOutsideCall,
        DeviceFingerprint,
        ClientVersion);

    private static readonly ContractRegistrationField[] _allContractFields =
    [
        ContractRegistrationField.PreferredLanguage,
        ContractRegistrationField.BirthDate,
        ContractRegistrationField.Nickname,
        ContractRegistrationField.Email,
        ContractRegistrationField.Password,
        ContractRegistrationField.TermsLanguage,
    ];

    private readonly IAccountRegistrationService _accountRegistrationService =
        Substitute.For<IAccountRegistrationService>();

    private readonly RegistrationService _registrationService;
    private DomainRegistrationForm? _receivedForm;

    public TestRegistrationService()
    {
        _accountRegistrationService.Register(
            Arg.Any<AccessAttempt>(),
            Arg.Do<DomainRegistrationForm>(form => _receivedForm = form));
        var clock = new FixedTimeProvider(_now);
        _registrationService = new RegistrationService(_accountRegistrationService, clock);
    }

    public static TheoryData<RegistrationProblem, RegistrationRejectionReason> Problems => new()
    {
        { RegistrationProblem.InvalidData, RegistrationRejectionReason.InvalidData },
        { RegistrationProblem.NicknameNotAllowed, RegistrationRejectionReason.NicknameNotAllowed },
        { RegistrationProblem.NicknameInUse, RegistrationRejectionReason.NicknameInUse },
        { RegistrationProblem.EmailInUse, RegistrationRejectionReason.EmailInUse },
        { RegistrationProblem.OutdatedTerms, RegistrationRejectionReason.OutdatedTerms },
    };

    public static TheoryData<DomainRegistrationField, ContractRegistrationField> Fields => new()
    {
        { DomainRegistrationField.PreferredLanguage, ContractRegistrationField.PreferredLanguage },
        { DomainRegistrationField.BirthDate, ContractRegistrationField.BirthDate },
        { DomainRegistrationField.Nickname, ContractRegistrationField.Nickname },
        { DomainRegistrationField.Email, ContractRegistrationField.Email },
        { DomainRegistrationField.Password, ContractRegistrationField.Password },
        { DomainRegistrationField.TermsLanguage, ContractRegistrationField.TermsLanguage },
    };

    public static TheoryData<VerificationRejection, EmailVerificationRejectionReason> VerificationRejections => new()
    {
        { VerificationRejection.Invalid, EmailVerificationRejectionReason.Invalid },
        { VerificationRejection.Expired, EmailVerificationRejectionReason.Expired },
    };

    public static TheoryData<DomainNicknameAvailability, ContractNicknameAvailability> Availabilities => new()
    {
        { DomainNicknameAvailability.Available, ContractNicknameAvailability.Available },
        { DomainNicknameAvailability.Invalid, ContractNicknameAvailability.Invalid },
        { DomainNicknameAvailability.NotAllowed, ContractNicknameAvailability.NotAllowed },
        { DomainNicknameAvailability.InUse, ContractNicknameAvailability.InUse },
    };

    public static TheoryData<DomainVerificationCodeDelivery, ContractVerificationCodeDelivery> Deliveries => new()
    {
        { DomainVerificationCodeDelivery.Sent, ContractVerificationCodeDelivery.Sent },
        { DomainVerificationCodeDelivery.NotSent, ContractVerificationCodeDelivery.NotSent },
    };

    [Fact]
    public void Register_Form_AsksWithSameAnswers()
    {
        var expectedForm = new FormSummary(
            Nickname,
            Email,
            Password,
            _birthDate,
            PreferredLanguage,
            TermsOfUse.CurrentVersion,
            TermsLanguage);

        _registrationService.Register(CreateForm(_birthDateAtMidnight), _device);

        Assert.Equal(expectedForm, SummarizeReceivedForm());
    }

    [Fact]
    public void Register_PaddedEmail_AsksWithTrimmedEmailConnectionAndClockTime()
    {
        ContractRegistrationForm form = CreateForm(_birthDateAtMidnight);
        form.Email = PaddedEmail;
        var expectedAttempt = new AccessAttempt(Email, _connection, _now);

        _registrationService.Register(form, _device);

        _accountRegistrationService.Received(1).Register(expectedAttempt, Arg.Any<DomainRegistrationForm>());
    }

    [Fact]
    public void Register_FormWithoutAnswers_AsksWithEmptyAnswersAndUnusableBirthDate()
    {
        var form = new ContractRegistrationForm();
        var expectedForm = new FormSummary(
            string.Empty,
            string.Empty,
            string.Empty,
            _unusableBirthDate,
            string.Empty,
            string.Empty,
            string.Empty);

        _registrationService.Register(form, _device);

        Assert.Equal(expectedForm, SummarizeReceivedForm());
    }

    [Fact]
    public void Register_BirthDateWithTime_AsksWithUnusableBirthDate()
    {
        _registrationService.Register(CreateForm(_birthDateWithTime), _device);

        _accountRegistrationService.Received(1).Register(
            Arg.Any<AccessAttempt>(),
            Arg.Is<DomainRegistrationForm>(form => form.BirthDate == _unusableBirthDate));
    }

    [Fact]
    public void Register_LocalBirthDate_AsksWithUnusableBirthDate()
    {
        _registrationService.Register(CreateForm(_localBirthDate), _device);

        _accountRegistrationService.Received(1).Register(
            Arg.Any<AccessAttempt>(),
            Arg.Is<DomainRegistrationForm>(form => form.BirthDate == _unusableBirthDate));
    }

    [Fact]
    public void Register_NullForm_ThrowsInvalidDataRejection()
    {
        Action register = () => _registrationService.Register(null, _device);

        RejectionSummary rejection = RecordRegistrationRejection(register);

        Assert.Equal(RegistrationRejectionReason.InvalidData, rejection.Reason);
    }

    [Fact]
    public void Register_NullForm_RejectsAllFields()
    {
        Action register = () => _registrationService.Register(null, _device);

        RejectionSummary rejection = RecordRegistrationRejection(register);

        Assert.Equal(_allContractFields, rejection.RejectedFields);
    }

    [Fact]
    public void Register_NullDevice_ThrowsInvalidDataRejection()
    {
        Action register = () => _registrationService.Register(CreateForm(_birthDateAtMidnight), null);

        RejectionSummary rejection = RecordRegistrationRejection(register);

        Assert.Equal(RegistrationRejectionReason.InvalidData, rejection.Reason);
    }

    [Theory]
    [MemberData(nameof(Problems))]
    public void Register_Rejected_ThrowsSameReason(RegistrationProblem problem, RegistrationRejectionReason expectedReason)
    {
        _accountRegistrationService.Register(default!, default!).ThrowsForAnyArgs(CreateRejection(problem, []));
        Action register = () => _registrationService.Register(CreateForm(_birthDateAtMidnight), _device);

        RejectionSummary rejection = RecordRegistrationRejection(register);

        Assert.Equal(expectedReason, rejection.Reason);
    }

    [Theory]
    [MemberData(nameof(Fields))]
    public void Register_RejectedField_ThrowsSameField(
        DomainRegistrationField field,
        ContractRegistrationField expectedField)
    {
        _accountRegistrationService.Register(default!, default!)
            .ThrowsForAnyArgs(CreateRejection(RegistrationProblem.InvalidData, [field]));
        ContractRegistrationField[] expectedFields = [expectedField];
        Action register = () => _registrationService.Register(CreateForm(_birthDateAtMidnight), _device);

        RejectionSummary rejection = RecordRegistrationRejection(register);

        Assert.Equal(expectedFields, rejection.RejectedFields);
    }

    [Fact]
    public void Register_NicknameInUse_ThrowsSameSuggestions()
    {
        var details = new RegistrationRejection(
            RegistrationProblem.NicknameInUse,
            [DomainRegistrationField.Nickname],
            [NicknameSuggestion]);
        _accountRegistrationService.Register(default!, default!)
            .ThrowsForAnyArgs(new RegistrationRejectedException(details));
        string[] expectedSuggestions = [NicknameSuggestion];
        Action register = () => _registrationService.Register(CreateForm(_birthDateAtMidnight), _device);

        RejectionSummary rejection = RecordRegistrationRejection(register);

        Assert.Equal(expectedSuggestions, rejection.NicknameSuggestions);
    }

    [Fact]
    public void Register_Rejected_ThrowsCurrentTermsVersion()
    {
        _accountRegistrationService.Register(default!, default!)
            .ThrowsForAnyArgs(CreateRejection(RegistrationProblem.OutdatedTerms, []));
        Action register = () => _registrationService.Register(CreateForm(_birthDateAtMidnight), _device);

        RejectionSummary rejection = RecordRegistrationRejection(register);

        Assert.Equal(TermsOfUse.CurrentVersion, rejection.CurrentTermsVersion);
    }

    [Fact]
    public void Register_UnknownProblem_ThrowsArgumentOutOfRangeException()
    {
        _accountRegistrationService.Register(default!, default!).ThrowsForAnyArgs(CreateRejection(UnknownProblem, []));

        Action register = () => _registrationService.Register(CreateForm(_birthDateAtMidnight), _device);

        Assert.Throws<ArgumentOutOfRangeException>(register);
    }

    [Fact]
    public void Register_OutdatedClient_ThrowsFaultWithTheMinimumVersion()
    {
        _accountRegistrationService.Register(default!, default!)
            .ThrowsForAnyArgs(new OutdatedClientException(_minimumVersion));
        ContractRegistrationForm form = CreateForm(_birthDateAtMidnight);
        Action register = () => _registrationService.Register(form, _device);

        Exception? exception = Record.Exception(register);

        var fault = exception as FaultException<OutdatedClientFault>;
        Assert.Equal(MinimumVersion, fault?.Detail.MinimumVersion);
    }

    [Fact]
    public void Register_NoFreeFriendCode_ThrowsUntypedFault()
    {
        _accountRegistrationService.Register(default!, default!).ThrowsForAnyArgs(new FriendCodeUnavailableException());

        Action register = () => _registrationService.Register(CreateForm(_birthDateAtMidnight), _device);

        Assert.Throws<FaultException>(register);
    }

    [Fact]
    public void Register_ConcurrentChange_ThrowsUntypedFault()
    {
        _accountRegistrationService.Register(default!, default!).ThrowsForAnyArgs(new ConcurrentChangeException());

        Action register = () => _registrationService.Register(CreateForm(_birthDateAtMidnight), _device);

        Assert.Throws<FaultException>(register);
    }

    [Fact]
    public void Register_DatabaseFailure_LeavesFailureToFaultHandler()
    {
        _accountRegistrationService.Register(default!, default!).ThrowsForAnyArgs(new FakeDbException());

        Action register = () => _registrationService.Register(CreateForm(_birthDateAtMidnight), _device);

        Assert.Throws<FakeDbException>(register);
    }

    [Theory]
    [MemberData(nameof(Deliveries))]
    public void Register_Delivery_ReturnsSameDelivery(
        DomainVerificationCodeDelivery delivery,
        ContractVerificationCodeDelivery expectedDelivery)
    {
        _accountRegistrationService.Register(default!, default!).ReturnsForAnyArgs(delivery);

        ContractVerificationCodeDelivery result = _registrationService.Register(CreateForm(_birthDateAtMidnight), _device);

        Assert.Equal(expectedDelivery, result);
    }

    [Fact]
    public void Register_UnknownDelivery_ThrowsArgumentOutOfRangeException()
    {
        _accountRegistrationService.Register(default!, default!).ReturnsForAnyArgs(UnknownDelivery);

        Action register = () => _registrationService.Register(CreateForm(_birthDateAtMidnight), _device);

        Assert.Throws<ArgumentOutOfRangeException>(register);
    }

    [Fact]
    public void CheckNickname_Nickname_AsksWithSameNickname()
    {
        ReturnCheck(DomainNicknameAvailability.Available, []);

        _registrationService.CheckNickname(Nickname);

        _accountRegistrationService.Received(1).CheckNickname(Nickname);
    }

    [Fact]
    public void CheckNickname_NullNickname_AsksWithEmptyNickname()
    {
        ReturnCheck(DomainNicknameAvailability.Invalid, []);

        _registrationService.CheckNickname(null);

        _accountRegistrationService.Received(1).CheckNickname(string.Empty);
    }

    [Theory]
    [MemberData(nameof(Availabilities))]
    public void CheckNickname_Availability_ReturnsSameAvailability(
        DomainNicknameAvailability availability,
        ContractNicknameAvailability expectedAvailability)
    {
        ReturnCheck(availability, []);

        NicknameCheckResult result = _registrationService.CheckNickname(Nickname);

        Assert.Equal(expectedAvailability, result.Availability);
    }

    [Fact]
    public void CheckNickname_InUse_ReturnsSameSuggestions()
    {
        string[] suggestions = [NicknameSuggestion];
        ReturnCheck(DomainNicknameAvailability.InUse, suggestions);

        NicknameCheckResult result = _registrationService.CheckNickname(Nickname);

        Assert.Equal(suggestions, result.Suggestions);
    }

    [Fact]
    public void CheckNickname_UnknownAvailability_ThrowsArgumentOutOfRangeException()
    {
        ReturnCheck(UnknownAvailability, []);

        Action checkNickname = () => _registrationService.CheckNickname(Nickname);

        Assert.Throws<ArgumentOutOfRangeException>(checkNickname);
    }

    [Fact]
    public void CheckNickname_DatabaseFailure_LeavesFailureToFaultHandler()
    {
        _accountRegistrationService.CheckNickname(default!).ThrowsForAnyArgs(new FakeDbException());

        Action checkNickname = () => _registrationService.CheckNickname(Nickname);

        Assert.Throws<FakeDbException>(checkNickname);
    }

    [Fact]
    public void VerifyEmail_PaddedIdentifier_AsksWithTrimmedIdentifierAndSameCode()
    {
        var expectedAttempt = new AccessAttempt(Email, _connection, _now);

        _registrationService.VerifyEmail(PaddedEmail, VerificationCode, _device);

        _accountRegistrationService.Received(1).VerifyEmail(expectedAttempt, VerificationCode);
    }

    [Fact]
    public void VerifyEmail_NullIdentifierAndCode_AsksWithEmptyValues()
    {
        _registrationService.VerifyEmail(null, null, _device);

        _accountRegistrationService.Received(1).VerifyEmail(
            Arg.Is<AccessAttempt>(attempt => attempt.EnteredIdentifier == string.Empty),
            string.Empty);
    }

    [Fact]
    public void VerifyEmail_NullDevice_ThrowsInvalidRejection()
    {
        Action verifyEmail = () => _registrationService.VerifyEmail(Email, VerificationCode, null);

        Assert.Equal(EmailVerificationRejectionReason.Invalid, RecordVerificationReason(verifyEmail));
    }

    [Theory]
    [MemberData(nameof(VerificationRejections))]
    public void VerifyEmail_Rejected_ThrowsSameReason(
        VerificationRejection rejection,
        EmailVerificationRejectionReason expectedReason)
    {
        _accountRegistrationService
            .WhenForAnyArgs(service => service.VerifyEmail(default!, default!))
            .Throw(new VerificationRejectedException(rejection));

        Action verifyEmail = () => _registrationService.VerifyEmail(Email, VerificationCode, _device);

        Assert.Equal(expectedReason, RecordVerificationReason(verifyEmail));
    }

    [Fact]
    public void VerifyEmail_UnknownRejection_ThrowsArgumentOutOfRangeException()
    {
        _accountRegistrationService
            .WhenForAnyArgs(service => service.VerifyEmail(default!, default!))
            .Throw(new VerificationRejectedException(UnknownVerificationRejection));

        Action verifyEmail = () => _registrationService.VerifyEmail(Email, VerificationCode, _device);

        Assert.Throws<ArgumentOutOfRangeException>(verifyEmail);
    }

    [Fact]
    public void ResendVerificationCode_PaddedIdentifier_AsksWithTrimmedIdentifierConnectionAndClockTime()
    {
        var expectedAttempt = new AccessAttempt(Email, _connection, _now);

        _registrationService.ResendVerificationCode(PaddedEmail, _device);

        _accountRegistrationService.Received(1).ResendVerificationCode(expectedAttempt);
    }

    [Fact]
    public void ResendVerificationCode_NullDevice_ThrowsInvalidRejection()
    {
        Action resend = () => _registrationService.ResendVerificationCode(Email, null);

        Assert.Equal(EmailVerificationRejectionReason.Invalid, RecordVerificationReason(resend));
    }

    [Fact]
    public void ResendVerificationCode_NoPendingAccount_ThrowsInvalidRejection()
    {
        _accountRegistrationService.ResendVerificationCode(default!)
            .ThrowsForAnyArgs(new VerificationRejectedException(VerificationRejection.Invalid));

        Action resend = () => _registrationService.ResendVerificationCode(Email, _device);

        Assert.Equal(EmailVerificationRejectionReason.Invalid, RecordVerificationReason(resend));
    }

    [Fact]
    public void ResendVerificationCode_Throttled_ThrowsFaultWithRetrySeconds()
    {
        _accountRegistrationService.ResendVerificationCode(default!)
            .ThrowsForAnyArgs(new VerificationResendThrottledException(RetryAfterSeconds));
        Action resend = () => _registrationService.ResendVerificationCode(Email, _device);

        Exception? exception = Record.Exception(resend);

        var fault = exception as FaultException<EmailVerificationResendThrottledFault>;
        Assert.Equal(RetryAfterSeconds, fault?.Detail.RetryAfterSeconds);
    }

    [Theory]
    [MemberData(nameof(Deliveries))]
    public void ResendVerificationCode_Delivery_ReturnsSameDelivery(
        DomainVerificationCodeDelivery delivery,
        ContractVerificationCodeDelivery expectedDelivery)
    {
        _accountRegistrationService.ResendVerificationCode(default!).ReturnsForAnyArgs(delivery);

        ContractVerificationCodeDelivery result = _registrationService.ResendVerificationCode(Email, _device);

        Assert.Equal(expectedDelivery, result);
    }

    private static ContractRegistrationForm CreateForm(DateTime birthDate)
    {
        var form = new ContractRegistrationForm
        {
            Nickname = Nickname,
            Email = Email,
            Password = Password,
            BirthDate = birthDate,
            PreferredLanguage = PreferredLanguage,
            TermsVersion = TermsOfUse.CurrentVersion,
            TermsLanguage = TermsLanguage,
        };
        return form;
    }

    private static RegistrationRejectedException CreateRejection(
        RegistrationProblem problem,
        DomainRegistrationField[] rejectedFields)
    {
        var details = new RegistrationRejection(problem, rejectedFields, []);
        return new RegistrationRejectedException(details);
    }

    private static RejectionSummary RecordRegistrationRejection(Action register)
    {
        Exception? exception = Record.Exception(register);
        var rejection = exception as FaultException<RegistrationRejectedFault>;
        RegistrationRejectedFault? fault = rejection?.Detail;
        return (fault?.Reason, fault?.RejectedFields, fault?.NicknameSuggestions, fault?.CurrentTermsVersion);
    }

    private static EmailVerificationRejectionReason? RecordVerificationReason(Action operation)
    {
        Exception? exception = Record.Exception(operation);
        var rejection = exception as FaultException<EmailVerificationRejectedFault>;
        return rejection?.Detail.Reason;
    }

    private FormSummary SummarizeReceivedForm()
    {
        DomainRegistrationForm form = _receivedForm ?? throw new InvalidOperationException(nameof(_receivedForm));
        return (
            form.Nickname,
            form.Email,
            form.Password,
            form.BirthDate,
            form.PreferredLanguage,
            form.TermsVersion,
            form.TermsLanguage);
    }

    private void ReturnCheck(DomainNicknameAvailability availability, string[] suggestions)
    {
        var check = new NicknameCheck(availability, suggestions);
        _accountRegistrationService.CheckNickname(default!).ReturnsForAnyArgs(check);
    }
}
