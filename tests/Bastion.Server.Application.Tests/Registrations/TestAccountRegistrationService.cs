using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Accounts;
using Bastion.Domain.Auditing;
using Bastion.Domain.Common;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Accounts.Login;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Friends.Search;
using Bastion.Server.Application.Mail;
using Bastion.Server.Application.Registrations;
using Bastion.Server.Application.Tests.Accounts;
using Bastion.Server.Application.Tests.Fakes;
using NSubstitute;
using Xunit;

namespace Bastion.Server.Application.Tests.Registrations;

public sealed class TestAccountRegistrationService
{
    private const string Nickname = "marta_muros";
    private const string Email = "marta@example.com";
    private const string MixedCaseEmail = "Marta@Example.com";
    private const string OtherNickname = "rival_one";
    private const string OtherEmail = "rival@example.com";
    private const string FirstTakenSuggestion = Nickname + "1";
    private const string TermInFirstSuggestion = "muros1";
    private const string MalformedNickname = "ab";
    private const string StrongPassword = "High-Tower9";
    private const string WeakPassword = "tower";
    private const string MalformedEmail = "marta@";
    private const string BannedTerm = "badword";
    private const string BannedNickname = "badword_99";
    private const string JoinedBannedNickname = "MyBadword";
    private const string OldTermsVersion = "2025.1";
    private const string WrongCode = "000000";
    private const string MalformedCode = "48291a";
    private const string UnknownIdentifier = "nobody";
    private const string UnsupportedLanguage = "fr";
    private const byte ClassicGameModeId = 1;
    private const byte QuickGameModeId = 3;
    private const int UnsavedAccountId = 0;
    private const int OneTransaction = 1;
    private const int TwoTransactions = 2;
    private const int MinutesAfterSending = 2;
    private const int RemainingResendSeconds = 180;
    private const int ResendIntervalSeconds = 300;
    private const byte NoFailedAttempts = 0;
    private const byte OneFailedAttempt = 1;

    private static readonly DateTime _now = new(2026, 11, 27, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _expiresAt = _now.Add(VerificationCodePolicy.RegistrationValidity);
    private static readonly DateTime _resendAllowedAt = _now.Add(VerificationCodePolicy.ResendInterval);
    private static readonly DateOnly _birthDate = new(2010, 6, 15);
    private static readonly DateOnly _latestBirthDate = DateOnly.MaxValue;
    private static readonly DateOnly _underAgeBirthDate = new(2020, 1, 1);
    private static readonly DateOnly _pastAgeLimitBirthDate = new(1900, 1, 1);
    private static readonly ClientConnection _connection = new("10.0.0.7", "device-1", "1.0.0");
    private static readonly ClientConnection _outdatedConnection = new("10.0.0.7", "device-1", "0.1.0");
    private static readonly byte[] _activeGameModeIds = [ClassicGameModeId, QuickGameModeId];
    private static readonly RegistrationField[] _birthDateField = [RegistrationField.BirthDate];
    private static readonly RegistrationField[] _preferredLanguageField = [RegistrationField.PreferredLanguage];
    private static readonly RegistrationField[] _termsLanguageField = [RegistrationField.TermsLanguage];
    private static readonly RegistrationField[] _emailField = [RegistrationField.Email];
    private static readonly RegistrationField[] _passwordField = [RegistrationField.Password];
    private static readonly RegistrationField[] _nicknameField = [RegistrationField.Nickname];
    private static readonly AccessLogResult[] _outdatedClientResults = [AccessLogResult.ClientOutdated];
    private static readonly string[] _expectedSuggestions = [Nickname + "2", Nickname + "3", Nickname + "4"];
    private static readonly string[] _firstThreeSuggestions = [Nickname + "1", Nickname + "2", Nickname + "3"];

    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeVerificationCodeGenerator _codeGenerator = new();
    private readonly IVerificationEmailSender _emailSender = Substitute.For<IVerificationEmailSender>();
    private readonly AccountRegistrationService _accountRegistrationService;

    public TestAccountRegistrationService()
    {
        var passwordHasher = new FakePasswordHasher();
        var friendCodeGenerator = new FakeFriendCodeGenerator();
        var changeRetry = new ConcurrentChangeRetry(_unitOfWork);
        _accountRegistrationService = new AccountRegistrationService(
            _unitOfWork, passwordHasher, _codeGenerator, friendCodeGenerator, _emailSender, changeRetry);
    }

    [Fact]
    public void Register_ValidForm_ReturnsSent()
    {
        RegistrationForm form = CreateForm(Nickname, Email);
        AccessAttempt attempt = CreateAttempt(Email, _now);

        VerificationCodeDelivery delivery = _accountRegistrationService.Register(attempt, form);

        Assert.Equal(VerificationCodeDelivery.Sent, delivery);
    }

    [Fact]
    public void Register_ValidForm_AddsPendingAccount()
    {
        RegistrationForm form = CreateForm(Nickname, Email);
        AccessAttempt attempt = CreateAttempt(Email, _now);

        _accountRegistrationService.Register(attempt, form);

        Assert.Equal(AccountStatus.Pending, _unitOfWork.AccountRepository.LastAddedAccount?.AccountStatus);
    }

    [Fact]
    public void Register_ValidForm_RunsOneTransaction()
    {
        RegistrationForm form = CreateForm(Nickname, Email);
        AccessAttempt attempt = CreateAttempt(Email, _now);

        _accountRegistrationService.Register(attempt, form);

        Assert.Equal(OneTransaction, _unitOfWork.TransactionCount);
    }

    [Fact]
    public void Register_MixedCaseEmail_StoresLowercaseEmail()
    {
        RegistrationForm form = CreateForm(Nickname, MixedCaseEmail);
        AccessAttempt attempt = CreateAttempt(MixedCaseEmail, _now);

        _accountRegistrationService.Register(attempt, form);

        Assert.Equal(Email, _unitOfWork.AccountRepository.LastAddedAccount?.Email);
    }

    [Theory]
    [InlineData("rival_one")]
    [InlineData("peón_ñandú")]
    public void Register_EnglishOrSpanishNickname_SavesSameNickname(string nickname)
    {
        RegistrationForm form = CreateForm(nickname, Email);
        AccessAttempt attempt = CreateAttempt(Email, _now);

        _accountRegistrationService.Register(attempt, form);

        Assert.Equal(nickname, _unitOfWork.AccountRepository.LastAddedAccount?.Nickname);
    }

    [Theory]
    [InlineData("rival@example.com")]
    [InlineData("a.villalobos@correo-universitario.uv.mx")]
    public void Register_EnglishOrSpanishEmail_SavesSameEmail(string email)
    {
        RegistrationForm form = CreateForm(Nickname, email);
        AccessAttempt attempt = CreateAttempt(email, _now);

        _accountRegistrationService.Register(attempt, form);

        Assert.Equal(email, _unitOfWork.AccountRepository.LastAddedAccount?.Email);
    }

    [Fact]
    public void Register_TwoActiveGameModes_StartsOneStatisticPerMode()
    {
        _unitOfWork.GameModeRepository.ActiveGameModeIds.AddRange(_activeGameModeIds);
        RegistrationForm form = CreateForm(Nickname, Email);
        AccessAttempt attempt = CreateAttempt(Email, _now);

        _accountRegistrationService.Register(attempt, form);

        IEnumerable<byte> startedGameModeIds = _unitOfWork.ModeStatisticRepository.ModeStatistics
            .Select(modeStatistic => modeStatistic.GameModeId);
        Assert.Equal(_activeGameModeIds, startedGameModeIds);
    }

    [Fact]
    public void Register_ValidForm_IssuesPendingRegistrationCode()
    {
        RegistrationForm form = CreateForm(Nickname, Email);
        AccessAttempt attempt = CreateAttempt(Email, _now);

        _accountRegistrationService.Register(attempt, form);

        IReadOnlyList<VerificationCode> pendingCodes = _unitOfWork.VerificationCodeRepository.ListPending(
            UnsavedAccountId,
            VerificationPurpose.Registration);
        Assert.Single(pendingCodes);
    }

    [Fact]
    public void Register_ValidForm_EmailsCode()
    {
        RegistrationForm form = CreateForm(Nickname, Email);
        AccessAttempt attempt = CreateAttempt(Email, _now);

        _accountRegistrationService.Register(attempt, form);

        _emailSender.Received(1).Send(
            Arg.Is<VerificationEmail>(email => email.Code == FakeVerificationCodeGenerator.Code));
    }

    [Fact]
    public void Register_ValidForm_SendsTheRegistrationEmail()
    {
        RegistrationForm form = CreateForm(Nickname, Email);
        AccessAttempt attempt = CreateAttempt(Email, _now);

        _accountRegistrationService.Register(attempt, form);

        _emailSender.Received(1).Send(
            Arg.Is<VerificationEmail>(email => email.Kind == VerificationEmailKind.Registration));
    }

    [Fact]
    public void Register_ValidForm_RecordsVerificationSent()
    {
        RegistrationForm form = CreateForm(Nickname, Email);
        AccessAttempt attempt = CreateAttempt(Email, _now);

        _accountRegistrationService.Register(attempt, form);

        Assert.Equal(_now, _unitOfWork.AccountRepository.LastAddedAccount?.LastVerificationSentAt);
    }

    [Fact]
    public void Register_ValidForm_RecordsRegistrationSucceeded()
    {
        RegistrationForm form = CreateForm(Nickname, Email);
        AccessAttempt attempt = CreateAttempt(Email, _now);

        _accountRegistrationService.Register(attempt, form);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[0];
        Assert.Equal(AccessLogResult.RegistrationSucceeded, accessLog.Result);
    }

    [Fact]
    public void Register_MailFails_ReturnsNotSent()
    {
        RegistrationForm form = CreateFormWithFailingMail();
        AccessAttempt attempt = CreateAttempt(Email, _now);

        VerificationCodeDelivery delivery = _accountRegistrationService.Register(attempt, form);

        Assert.Equal(VerificationCodeDelivery.NotSent, delivery);
    }

    [Fact]
    public void Register_MailFails_LeavesVerificationUnsent()
    {
        RegistrationForm form = CreateFormWithFailingMail();
        AccessAttempt attempt = CreateAttempt(Email, _now);

        _accountRegistrationService.Register(attempt, form);

        Lookup<Account> foundAccount = _unitOfWork.AccountRepository.FindByLoginIdentifier(Email);
        Account savedAccount = foundAccount.GetValue();
        Assert.Null(savedAccount.LastVerificationSentAt);
    }

    [Fact]
    public void Register_MailFails_RecordsRegistrationMailFailed()
    {
        RegistrationForm form = CreateFormWithFailingMail();
        AccessAttempt attempt = CreateAttempt(Email, _now);

        _accountRegistrationService.Register(attempt, form);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[0];
        Assert.Equal(AccessLogResult.RegistrationMailFailed, accessLog.Result);
    }

    [Fact]
    public void Register_UnderAge_RejectsBirthDate()
    {
        RegistrationForm form = CreateFormWith(_underAgeBirthDate, StrongPassword, TermsOfUse.CurrentVersion);
        AccessAttempt attempt = CreateAttempt(Email, _now);
        Action register = () => _accountRegistrationService.Register(attempt, form);

        Exception? exception = Record.Exception(register);

        var rejection = exception as RegistrationRejectedException;
        Assert.Equal(_birthDateField, rejection?.Rejection.RejectedFields);
    }

    [Fact]
    public void Register_PastAgeLimit_RejectsBirthDate()
    {
        RegistrationForm form = CreateFormWith(_pastAgeLimitBirthDate, StrongPassword, TermsOfUse.CurrentVersion);
        AccessAttempt attempt = CreateAttempt(Email, _now);
        Action register = () => _accountRegistrationService.Register(attempt, form);

        Exception? exception = Record.Exception(register);

        var rejection = exception as RegistrationRejectedException;
        Assert.Equal(_birthDateField, rejection?.Rejection.RejectedFields);
    }

    [Fact]
    public void Register_UnderAge_RecordsNoIdentifier()
    {
        RegistrationForm form = CreateFormWith(_underAgeBirthDate, StrongPassword, TermsOfUse.CurrentVersion);
        AccessAttempt attempt = CreateAttempt(Email, _now);
        Action register = () => _accountRegistrationService.Register(attempt, form);

        _ = Record.Exception(register);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[0];
        Assert.Equal(string.Empty, accessLog.EnteredIdentifier);
    }

    [Fact]
    public void Register_MalformedEmail_RejectsEmail()
    {
        RegistrationForm form = CreateForm(Nickname, MalformedEmail);
        AccessAttempt attempt = CreateAttempt(MalformedEmail, _now);
        Action register = () => _accountRegistrationService.Register(attempt, form);

        Exception? exception = Record.Exception(register);

        var rejection = exception as RegistrationRejectedException;
        Assert.Equal(_emailField, rejection?.Rejection.RejectedFields);
    }

    [Fact]
    public void Register_WeakPassword_RejectsPassword()
    {
        RegistrationForm form = CreateFormWith(_birthDate, WeakPassword, TermsOfUse.CurrentVersion);
        AccessAttempt attempt = CreateAttempt(Email, _now);
        Action register = () => _accountRegistrationService.Register(attempt, form);

        Exception? exception = Record.Exception(register);

        var rejection = exception as RegistrationRejectedException;
        Assert.Equal(_passwordField, rejection?.Rejection.RejectedFields);
    }

    [Fact]
    public void Register_MalformedNickname_RejectsNickname()
    {
        RegistrationForm form = CreateForm(MalformedNickname, Email);
        AccessAttempt attempt = CreateAttempt(Email, _now);
        Action register = () => _accountRegistrationService.Register(attempt, form);

        Exception? exception = Record.Exception(register);

        var rejection = exception as RegistrationRejectedException;
        Assert.Equal(_nicknameField, rejection?.Rejection.RejectedFields);
    }

    [Fact]
    public void Register_BannedNickname_RejectsNicknameNotAllowed()
    {
        _unitOfWork.BannedWordRepository.NicknameTerms.Add(BannedTerm);
        RegistrationForm form = CreateForm(BannedNickname, Email);
        AccessAttempt attempt = CreateAttempt(Email, _now);
        Action register = () => _accountRegistrationService.Register(attempt, form);

        Exception? exception = Record.Exception(register);

        var rejection = exception as RegistrationRejectedException;
        Assert.Equal(RegistrationProblem.NicknameNotAllowed, rejection?.Rejection.Problem);
    }

    [Fact]
    public void CheckNickname_FreeNickname_ReturnsAvailable()
    {
        NicknameCheck check = _accountRegistrationService.CheckNickname(Nickname);

        Assert.Equal(NicknameAvailability.Available, check.Availability);
    }

    [Fact]
    public void CheckNickname_MalformedNickname_ReturnsInvalid()
    {
        NicknameCheck check = _accountRegistrationService.CheckNickname(MalformedNickname);

        Assert.Equal(NicknameAvailability.Invalid, check.Availability);
    }

    [Fact]
    public void CheckNickname_BannedTerm_ReturnsNotAllowed()
    {
        _unitOfWork.BannedWordRepository.NicknameTerms.Add(BannedTerm);

        NicknameCheck check = _accountRegistrationService.CheckNickname(BannedNickname);

        Assert.Equal(NicknameAvailability.NotAllowed, check.Availability);
    }

    [Fact]
    public void CheckNickname_BannedWordJoinedToAnother_ReturnsNotAllowed()
    {
        _unitOfWork.BannedWordRepository.NicknameTerms.Add(BannedTerm);

        NicknameCheck check = _accountRegistrationService.CheckNickname(JoinedBannedNickname);

        Assert.Equal(NicknameAvailability.NotAllowed, check.Availability);
    }

    [Fact]
    public void CheckNickname_TakenNickname_ReturnsInUse()
    {
        AddAccount(Nickname, OtherEmail);

        NicknameCheck check = _accountRegistrationService.CheckNickname(Nickname);

        Assert.Equal(NicknameAvailability.InUse, check.Availability);
    }

    [Fact]
    public void CheckNickname_TakenNicknameAndFirstSuggestion_SuggestsNextFreeNicknames()
    {
        AddAccount(Nickname, OtherEmail);
        AddAccount(FirstTakenSuggestion, MixedCaseEmail);

        NicknameCheck check = _accountRegistrationService.CheckNickname(Nickname);

        Assert.Equal(_expectedSuggestions, check.Suggestions);
    }

    [Fact]
    public void CheckNickname_BannedFirstSuggestion_SuggestsNextAllowedNicknames()
    {
        AddAccount(Nickname, OtherEmail);
        _unitOfWork.BannedWordRepository.NicknameTerms.Add(TermInFirstSuggestion);

        NicknameCheck check = _accountRegistrationService.CheckNickname(Nickname);

        Assert.Equal(_expectedSuggestions, check.Suggestions);
    }

    [Fact]
    public void CheckNickname_TakenNickname_SavesNothing()
    {
        AddAccount(Nickname, OtherEmail);

        _accountRegistrationService.CheckNickname(Nickname);

        Assert.Empty(_unitOfWork.AccessLogRepository.AccessLogs);
    }

    [Fact]
    public void Register_TakenNickname_RejectsNicknameInUse()
    {
        AddAccount(Nickname, OtherEmail);
        RegistrationForm form = CreateForm(Nickname, Email);
        AccessAttempt attempt = CreateAttempt(Email, _now);
        Action register = () => _accountRegistrationService.Register(attempt, form);

        Exception? exception = Record.Exception(register);

        var rejection = exception as RegistrationRejectedException;
        Assert.Equal(RegistrationProblem.NicknameInUse, rejection?.Rejection.Problem);
    }

    [Fact]
    public void Register_TakenNicknameAndFirstSuggestion_SuggestsNextFreeNicknames()
    {
        AddAccount(Nickname, OtherEmail);
        AddAccount(FirstTakenSuggestion, MixedCaseEmail);
        RegistrationForm form = CreateForm(Nickname, Email);
        AccessAttempt attempt = CreateAttempt(Email, _now);
        Action register = () => _accountRegistrationService.Register(attempt, form);

        Exception? exception = Record.Exception(register);

        var rejection = exception as RegistrationRejectedException;
        Assert.Equal(_expectedSuggestions, rejection?.Rejection.NicknameSuggestions);
    }

    [Fact]
    public void Register_TakenEmail_RejectsEmailInUse()
    {
        AddAccount(OtherNickname, Email);
        RegistrationForm form = CreateForm(Nickname, Email);
        AccessAttempt attempt = CreateAttempt(Email, _now);
        Action register = () => _accountRegistrationService.Register(attempt, form);

        Exception? exception = Record.Exception(register);

        var rejection = exception as RegistrationRejectedException;
        Assert.Equal(RegistrationProblem.EmailInUse, rejection?.Rejection.Problem);
    }

    [Fact]
    public void Register_OldTermsVersion_RejectsOutdatedTerms()
    {
        RegistrationForm form = CreateFormWith(_birthDate, StrongPassword, OldTermsVersion);
        AccessAttempt attempt = CreateAttempt(Email, _now);
        Action register = () => _accountRegistrationService.Register(attempt, form);

        Exception? exception = Record.Exception(register);

        var rejection = exception as RegistrationRejectedException;
        Assert.Equal(RegistrationProblem.OutdatedTerms, rejection?.Rejection.Problem);
    }

    [Fact]
    public void Register_TakenEmail_RecordsRegistrationRejected()
    {
        AddAccount(OtherNickname, Email);
        RegistrationForm form = CreateForm(Nickname, Email);
        AccessAttempt attempt = CreateAttempt(Email, _now);
        Action register = () => _accountRegistrationService.Register(attempt, form);

        _ = Record.Exception(register);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[0];
        Assert.Equal(AccessLogResult.RegistrationRejected, accessLog.Result);
    }

    [Fact]
    public void Register_TakenEmail_AddsNoAccount()
    {
        AddAccount(OtherNickname, Email);
        RegistrationForm form = CreateForm(Nickname, Email);
        AccessAttempt attempt = CreateAttempt(Email, _now);
        Action register = () => _accountRegistrationService.Register(attempt, form);

        _ = Record.Exception(register);

        Assert.Null(_unitOfWork.AccountRepository.LastAddedAccount);
    }

    [Fact]
    public void Register_FriendCodeAlreadyTaken_ThrowsFriendCodeUnavailableException()
    {
        Account owner = AccountSampleFactory.CreatePendingWithFriendCode(
            OtherNickname,
            OtherEmail,
            FakeFriendCodeGenerator.FriendCode);
        _unitOfWork.AccountRepository.AddAccount(owner);
        RegistrationForm form = CreateForm(Nickname, Email);
        AccessAttempt attempt = CreateAttempt(Email, _now);

        Action register = () => _accountRegistrationService.Register(attempt, form);

        Assert.Throws<FriendCodeUnavailableException>(register);
    }

    [Fact]
    public void Register_NicknameTakenWhileSaving_RejectsNicknameInUse()
    {
        _unitOfWork.TransactionFailure = new DuplicateAccountFieldException(AccountUniqueField.Nickname);
        RegistrationForm form = CreateForm(Nickname, Email);
        AccessAttempt attempt = CreateAttempt(Email, _now);
        Action register = () => _accountRegistrationService.Register(attempt, form);

        Exception? exception = Record.Exception(register);

        var rejection = exception as RegistrationRejectedException;
        Assert.Equal(RegistrationProblem.NicknameInUse, rejection?.Rejection.Problem);
    }

    [Fact]
    public void Register_NicknameTakenWhileSaving_SuggestsFreeNicknames()
    {
        _unitOfWork.TransactionFailure = new DuplicateAccountFieldException(AccountUniqueField.Nickname);
        RegistrationForm form = CreateForm(Nickname, Email);
        AccessAttempt attempt = CreateAttempt(Email, _now);
        Action register = () => _accountRegistrationService.Register(attempt, form);

        Exception? exception = Record.Exception(register);

        var rejection = exception as RegistrationRejectedException;
        Assert.Equal(_firstThreeSuggestions, rejection?.Rejection.NicknameSuggestions);
    }

    [Fact]
    public void Register_EmailTakenWhileSaving_RejectsEmailInUse()
    {
        _unitOfWork.TransactionFailure = new DuplicateAccountFieldException(AccountUniqueField.Email);
        RegistrationForm form = CreateForm(Nickname, Email);
        AccessAttempt attempt = CreateAttempt(Email, _now);
        Action register = () => _accountRegistrationService.Register(attempt, form);

        Exception? exception = Record.Exception(register);

        var rejection = exception as RegistrationRejectedException;
        Assert.Equal(RegistrationProblem.EmailInUse, rejection?.Rejection.Problem);
    }

    [Fact]
    public void Register_EmailTakenWhileSaving_RecordsRegistrationRejected()
    {
        _unitOfWork.TransactionFailure = new DuplicateAccountFieldException(AccountUniqueField.Email);
        RegistrationForm form = CreateForm(Nickname, Email);
        AccessAttempt attempt = CreateAttempt(Email, _now);
        Action register = () => _accountRegistrationService.Register(attempt, form);

        _ = Record.Exception(register);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[0];
        Assert.Equal(AccessLogResult.RegistrationRejected, accessLog.Result);
    }

    [Fact]
    public void Register_EmailTakenWhileSaving_SendsNoEmail()
    {
        _unitOfWork.TransactionFailure = new DuplicateAccountFieldException(AccountUniqueField.Email);
        RegistrationForm form = CreateForm(Nickname, Email);
        AccessAttempt attempt = CreateAttempt(Email, _now);
        Action register = () => _accountRegistrationService.Register(attempt, form);

        _ = Record.Exception(register);

        _emailSender.DidNotReceiveWithAnyArgs().Send(default!);
    }

    [Fact]
    public void Register_FriendCodeTakenWhileSaving_ThrowsFriendCodeUnavailableException()
    {
        _unitOfWork.TransactionFailure = new DuplicateAccountFieldException(AccountUniqueField.FriendCode);
        RegistrationForm form = CreateForm(Nickname, Email);
        AccessAttempt attempt = CreateAttempt(Email, _now);

        Action register = () => _accountRegistrationService.Register(attempt, form);

        Assert.Throws<FriendCodeUnavailableException>(register);
    }

    [Fact]
    public void VerifyEmail_CorrectCode_ActivatesAccount()
    {
        (Account account, VerificationCode _) = AddPendingRegistration();
        AccessAttempt attempt = CreateAttempt(Email, _now);

        _accountRegistrationService.VerifyEmail(attempt, FakeVerificationCodeGenerator.Code);

        Assert.Equal(AccountStatus.Active, account.AccountStatus);
    }

    [Fact]
    public void VerifyEmail_CorrectCode_MarksCodeUsed()
    {
        (Account _, VerificationCode code) = AddPendingRegistration();
        AccessAttempt attempt = CreateAttempt(Email, _now);

        _accountRegistrationService.VerifyEmail(attempt, FakeVerificationCodeGenerator.Code);

        Assert.Equal(VerificationStatus.Used, code.Status);
    }

    [Fact]
    public void VerifyEmail_CorrectCode_RecordsAccountVerified()
    {
        AddPendingRegistration();
        AccessAttempt attempt = CreateAttempt(Email, _now);

        _accountRegistrationService.VerifyEmail(attempt, FakeVerificationCodeGenerator.Code);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[0];
        Assert.Equal(AccessLogResult.AccountVerified, accessLog.Result);
    }

    [Fact]
    public void VerifyEmail_WrongCode_RejectsInvalid()
    {
        AddPendingRegistration();
        AccessAttempt attempt = CreateAttempt(Email, _now);
        Action verifyEmail = () => _accountRegistrationService.VerifyEmail(attempt, WrongCode);

        Exception? exception = Record.Exception(verifyEmail);

        var rejection = exception as VerificationRejectedException;
        Assert.Equal(VerificationRejection.Invalid, rejection?.Rejection);
    }

    [Fact]
    public void VerifyEmail_WrongCode_CountsFailedAttempt()
    {
        (Account _, VerificationCode code) = AddPendingRegistration();
        AccessAttempt attempt = CreateAttempt(Email, _now);
        Action verifyEmail = () => _accountRegistrationService.VerifyEmail(attempt, WrongCode);

        _ = Record.Exception(verifyEmail);

        Assert.Equal(OneFailedAttempt, code.Attempts);
    }

    [Fact]
    public void VerifyEmail_MalformedCode_CountsNoAttempt()
    {
        (Account _, VerificationCode code) = AddPendingRegistration();
        AccessAttempt attempt = CreateAttempt(Email, _now);
        Action verifyEmail = () => _accountRegistrationService.VerifyEmail(attempt, MalformedCode);

        _ = Record.Exception(verifyEmail);

        Assert.Equal(NoFailedAttempts, code.Attempts);
    }

    [Fact]
    public void VerifyEmail_UnknownIdentifier_RejectsInvalid()
    {
        AddPendingRegistration();
        AccessAttempt attempt = CreateAttempt(UnknownIdentifier, _now);
        Action verifyEmail = () => _accountRegistrationService.VerifyEmail(attempt, FakeVerificationCodeGenerator.Code);

        Exception? exception = Record.Exception(verifyEmail);

        var rejection = exception as VerificationRejectedException;
        Assert.Equal(VerificationRejection.Invalid, rejection?.Rejection);
    }

    [Fact]
    public void VerifyEmail_ActiveAccount_RejectsInvalid()
    {
        (Account account, VerificationCode _) = AddPendingRegistration();
        account.Activate();
        AccessAttempt attempt = CreateAttempt(Email, _now);
        Action verifyEmail = () => _accountRegistrationService.VerifyEmail(attempt, FakeVerificationCodeGenerator.Code);

        Exception? exception = Record.Exception(verifyEmail);

        var rejection = exception as VerificationRejectedException;
        Assert.Equal(VerificationRejection.Invalid, rejection?.Rejection);
    }

    [Fact]
    public void VerifyEmail_ExpiredCorrectCode_RejectsExpired()
    {
        AddPendingRegistration();
        AccessAttempt attempt = CreateAttempt(Email, _expiresAt);
        Action verifyEmail = () => _accountRegistrationService.VerifyEmail(attempt, FakeVerificationCodeGenerator.Code);

        Exception? exception = Record.Exception(verifyEmail);

        var rejection = exception as VerificationRejectedException;
        Assert.Equal(VerificationRejection.Expired, rejection?.Rejection);
    }

    [Fact]
    public void VerifyEmail_ExpiredCorrectCode_InvalidatesCode()
    {
        (Account _, VerificationCode code) = AddPendingRegistration();
        AccessAttempt attempt = CreateAttempt(Email, _expiresAt);
        Action verifyEmail = () => _accountRegistrationService.VerifyEmail(attempt, FakeVerificationCodeGenerator.Code);

        _ = Record.Exception(verifyEmail);

        Assert.Equal(VerificationStatus.Invalidated, code.Status);
    }

    [Fact]
    public void VerifyEmail_ExpiredWrongCode_RejectsInvalid()
    {
        AddPendingRegistration();
        AccessAttempt attempt = CreateAttempt(Email, _expiresAt);
        Action verifyEmail = () => _accountRegistrationService.VerifyEmail(attempt, WrongCode);

        Exception? exception = Record.Exception(verifyEmail);

        var rejection = exception as VerificationRejectedException;
        Assert.Equal(VerificationRejection.Invalid, rejection?.Rejection);
    }

    [Fact]
    public void VerifyEmail_WrongCodeChangedByAnotherRequest_RejectsInvalid()
    {
        AddPendingRegistration();
        _unitOfWork.SaveFailure = new ConcurrentChangeException();
        AccessAttempt attempt = CreateAttempt(Email, _now);
        Action verifyEmail = () => _accountRegistrationService.VerifyEmail(attempt, WrongCode);

        Exception? exception = Record.Exception(verifyEmail);

        var rejection = exception as VerificationRejectedException;
        Assert.Equal(VerificationRejection.Invalid, rejection?.Rejection);
    }

    [Fact]
    public void VerifyEmail_CorrectCodeChangedByAnotherRequest_RejectsInvalid()
    {
        AddPendingRegistration();
        _unitOfWork.SaveFailure = new ConcurrentChangeException();
        AccessAttempt attempt = CreateAttempt(Email, _now);
        Action verifyEmail = () => _accountRegistrationService.VerifyEmail(attempt, FakeVerificationCodeGenerator.Code);

        Exception? exception = Record.Exception(verifyEmail);

        var rejection = exception as VerificationRejectedException;
        Assert.Equal(VerificationRejection.Invalid, rejection?.Rejection);
    }

    [Fact]
    public void ResendVerificationCode_NoCodeSentYet_ReturnsSent()
    {
        AddPendingRegistration();
        AccessAttempt attempt = CreateAttempt(Email, _now);

        VerificationCodeDelivery delivery = _accountRegistrationService.ResendVerificationCode(attempt);

        Assert.Equal(VerificationCodeDelivery.Sent, delivery);
    }

    [Fact]
    public void ResendVerificationCode_AtResendInterval_InvalidatesOldCode()
    {
        (Account account, VerificationCode oldCode) = AddPendingRegistration();
        account.RecordVerificationSent(_now);
        AccessAttempt attempt = CreateAttempt(Email, _resendAllowedAt);

        _accountRegistrationService.ResendVerificationCode(attempt);

        Assert.Equal(VerificationStatus.Invalidated, oldCode.Status);
    }

    [Fact]
    public void ResendVerificationCode_AtResendInterval_IssuesNewPendingCode()
    {
        (Account account, VerificationCode _) = AddPendingRegistration();
        account.RecordVerificationSent(_now);
        AccessAttempt attempt = CreateAttempt(Email, _resendAllowedAt);

        _accountRegistrationService.ResendVerificationCode(attempt);

        IReadOnlyList<VerificationCode> pendingCodes = _unitOfWork.VerificationCodeRepository.ListPending(
            UnsavedAccountId,
            VerificationPurpose.Registration);
        VerificationCode newCode = pendingCodes[0];
        Assert.Equal(_resendAllowedAt, newCode.IssuedAt);
    }

    [Fact]
    public void ResendVerificationCode_AtResendInterval_RecordsVerificationSent()
    {
        (Account account, VerificationCode _) = AddPendingRegistration();
        account.RecordVerificationSent(_now);
        AccessAttempt attempt = CreateAttempt(Email, _resendAllowedAt);

        _accountRegistrationService.ResendVerificationCode(attempt);

        Assert.Equal(_resendAllowedAt, account.LastVerificationSentAt);
    }

    [Fact]
    public void ResendVerificationCode_TwoMinutesAfterSending_RejectsForRemainingSeconds()
    {
        (Account account, VerificationCode _) = AddPendingRegistration();
        account.RecordVerificationSent(_now);
        DateTime twoMinutesLater = _now.AddMinutes(MinutesAfterSending);
        AccessAttempt attempt = CreateAttempt(Email, twoMinutesLater);
        Action resendVerificationCode = () => _accountRegistrationService.ResendVerificationCode(attempt);

        Exception? exception = Record.Exception(resendVerificationCode);

        var rejection = exception as VerificationResendThrottledException;
        Assert.Equal(RemainingResendSeconds, rejection?.RemainingSeconds);
    }

    [Fact]
    public void ResendVerificationCode_UnknownIdentifier_RejectsInvalid()
    {
        AccessAttempt attempt = CreateAttempt(UnknownIdentifier, _now);
        Action resendVerificationCode = () => _accountRegistrationService.ResendVerificationCode(attempt);

        Exception? exception = Record.Exception(resendVerificationCode);

        var rejection = exception as VerificationRejectedException;
        Assert.Equal(VerificationRejection.Invalid, rejection?.Rejection);
    }

    [Fact]
    public void ResendVerificationCode_MailFails_ReturnsNotSent()
    {
        AddPendingRegistration();
        _emailSender.WhenForAnyArgs(sender => sender.Send(default!)).Throw(new VerificationEmailException());
        AccessAttempt attempt = CreateAttempt(Email, _now);

        VerificationCodeDelivery delivery = _accountRegistrationService.ResendVerificationCode(attempt);

        Assert.Equal(VerificationCodeDelivery.NotSent, delivery);
    }

    [Fact]
    public void ResendVerificationCode_MailFails_RestoresPreviousSendTime()
    {
        (Account account, VerificationCode _) = AddPendingRegistration();
        account.RecordVerificationSent(_now);
        _emailSender.WhenForAnyArgs(sender => sender.Send(default!)).Throw(new VerificationEmailException());
        AccessAttempt attempt = CreateAttempt(Email, _resendAllowedAt);

        _accountRegistrationService.ResendVerificationCode(attempt);

        Assert.Equal(_now, account.LastVerificationSentAt);
    }

    [Fact]
    public void ResendVerificationCode_MailFails_KeepsPreviousCode()
    {
        (Account _, VerificationCode previousCode) = AddPendingRegistration();
        _emailSender.WhenForAnyArgs(sender => sender.Send(default!)).Throw(new VerificationEmailException());
        AccessAttempt attempt = CreateAttempt(Email, _now);

        _accountRegistrationService.ResendVerificationCode(attempt);

        Assert.Equal(VerificationStatus.Pending, previousCode.Status);
    }

    [Fact]
    public void ResendVerificationCode_FirstSendFails_LeavesVerificationUnsent()
    {
        (Account account, VerificationCode _) = AddPendingRegistration();
        _emailSender.WhenForAnyArgs(sender => sender.Send(default!)).Throw(new VerificationEmailException());
        AccessAttempt attempt = CreateAttempt(Email, _now);

        _accountRegistrationService.ResendVerificationCode(attempt);

        Assert.Null(account.LastVerificationSentAt);
    }

    [Fact]
    public void ResendVerificationCode_AskedByAnotherRequest_RejectsForWholeInterval()
    {
        AddPendingRegistration();
        _unitOfWork.SaveFailure = new ConcurrentChangeException();
        AccessAttempt attempt = CreateAttempt(Email, _now);
        Action resendVerificationCode = () => _accountRegistrationService.ResendVerificationCode(attempt);

        Exception? exception = Record.Exception(resendVerificationCode);

        var rejection = exception as VerificationResendThrottledException;
        Assert.Equal(ResendIntervalSeconds, rejection?.RemainingSeconds);
    }

    [Fact]
    public void ResendVerificationCode_AskedByAnotherRequest_SendsNoEmail()
    {
        AddPendingRegistration();
        _unitOfWork.SaveFailure = new ConcurrentChangeException();
        AccessAttempt attempt = CreateAttempt(Email, _now);
        Action resendVerificationCode = () => _accountRegistrationService.ResendVerificationCode(attempt);

        _ = Record.Exception(resendVerificationCode);

        _emailSender.DidNotReceiveWithAnyArgs().Send(default!);
    }

    [Fact]
    public void ResendVerificationCode_CodeChangedWhileSending_TriesToReplaceItTwice()
    {
        AddPendingRegistration();
        var concurrentChange = new ConcurrentChangeException();
        _emailSender
            .WhenForAnyArgs(sender => sender.Send(default!))
            .Do(_ => _unitOfWork.TransactionFailure = concurrentChange);
        AccessAttempt attempt = CreateAttempt(Email, _now);
        Action resendVerificationCode = () => _accountRegistrationService.ResendVerificationCode(attempt);

        _ = Record.Exception(resendVerificationCode);

        Assert.Equal(TwoTransactions, _unitOfWork.TransactionCount);
    }

    [Fact]
    public void ResendVerificationCode_AccountVerifiedWhileSending_IssuesNoCode()
    {
        (Account account, VerificationCode previousCode) = AddPendingRegistration();
        _emailSender
            .WhenForAnyArgs(sender => sender.Send(default!))
            .Do(_ => VerifyAccount(account, previousCode));
        AccessAttempt attempt = CreateAttempt(Email, _now);

        _accountRegistrationService.ResendVerificationCode(attempt);

        IReadOnlyList<VerificationCode> pendingCodes = _unitOfWork.VerificationCodeRepository.ListPending(
            UnsavedAccountId,
            VerificationPurpose.Registration);
        Assert.Empty(pendingCodes);
    }

    [Fact]
    public void Register_OutdatedClient_ThrowsOutdatedClientException()
    {
        RegistrationForm form = CreateForm(Nickname, Email);
        var attempt = new AccessAttempt(Email, _outdatedConnection, _now);
        Action register = () => _accountRegistrationService.Register(attempt, form);

        Assert.Throws<OutdatedClientException>(register);
    }

    [Fact]
    public void Register_OutdatedClient_DoesNotCreateAnAccount()
    {
        RegistrationForm form = CreateForm(Nickname, Email);
        var attempt = new AccessAttempt(Email, _outdatedConnection, _now);
        Action register = () => _accountRegistrationService.Register(attempt, form);

        _ = Record.Exception(register);

        Assert.Null(_unitOfWork.AccountRepository.LastAddedAccount);
    }

    [Fact]
    public void Register_OutdatedClient_RecordsClientOutdated()
    {
        RegistrationForm form = CreateForm(Nickname, Email);
        var attempt = new AccessAttempt(Email, _outdatedConnection, _now);
        Action register = () => _accountRegistrationService.Register(attempt, form);

        _ = Record.Exception(register);

        IEnumerable<AccessLogResult> recordedResults = _unitOfWork.AccessLogRepository.AccessLogs
            .Select(accessLog => accessLog.Result);
        Assert.Equal(_outdatedClientResults, recordedResults);
    }

    private static void VerifyAccount(Account account, VerificationCode code)
    {
        account.Activate();
        code.MarkUsed();
    }

    [Fact]
    public void Register_LatestPossibleBirthDate_RejectsBirthDate()
    {
        RegistrationForm form = CreateFormWith(_latestBirthDate, StrongPassword, TermsOfUse.CurrentVersion);
        AccessAttempt attempt = CreateAttempt(Email, _now);
        Action register = () => _accountRegistrationService.Register(attempt, form);

        Exception? exception = Record.Exception(register);

        var rejection = exception as RegistrationRejectedException;
        Assert.Equal(_birthDateField, rejection?.Rejection.RejectedFields);
    }

    [Fact]
    public void Register_UnsupportedPreferredLanguage_RejectsPreferredLanguage()
    {
        RegistrationForm form = CreateFormWithLanguages(UnsupportedLanguage, AccountPolicy.SpanishLanguageCode);
        AccessAttempt attempt = CreateAttempt(Email, _now);
        Action register = () => _accountRegistrationService.Register(attempt, form);

        Exception? exception = Record.Exception(register);

        var rejection = exception as RegistrationRejectedException;
        Assert.Equal(_preferredLanguageField, rejection?.Rejection.RejectedFields);
    }

    [Fact]
    public void Register_UnsupportedTermsLanguage_RejectsTermsLanguage()
    {
        RegistrationForm form = CreateFormWithLanguages(AccountPolicy.SpanishLanguageCode, UnsupportedLanguage);
        AccessAttempt attempt = CreateAttempt(Email, _now);
        Action register = () => _accountRegistrationService.Register(attempt, form);

        Exception? exception = Record.Exception(register);

        var rejection = exception as RegistrationRejectedException;
        Assert.Equal(_termsLanguageField, rejection?.Rejection.RejectedFields);
    }

    [Fact]
    public void Register_TakenEmailWithOldTerms_RejectsEmailInUse()
    {
        AddAccount(OtherNickname, Email);
        RegistrationForm form = CreateFormWith(_birthDate, StrongPassword, OldTermsVersion);
        AccessAttempt attempt = CreateAttempt(Email, _now);
        Action register = () => _accountRegistrationService.Register(attempt, form);

        Exception? exception = Record.Exception(register);

        var rejection = exception as RegistrationRejectedException;
        Assert.Equal(RegistrationProblem.EmailInUse, rejection?.Rejection.Problem);
    }

    [Fact]
    public void Register_ValidForm_StoresTheHashedPassword()
    {
        RegistrationForm form = CreateForm(Nickname, Email);
        AccessAttempt attempt = CreateAttempt(Email, _now);
        byte[] expectedHash = FakePasswordHasher.ComputeHash(StrongPassword);

        _accountRegistrationService.Register(attempt, form);

        Assert.Equal(expectedHash, _unitOfWork.AccountRepository.LastAddedAccount?.PasswordHash);
    }

    [Fact]
    public void Register_EnglishTerms_StoresTheTermsLanguage()
    {
        RegistrationForm form = CreateFormWithLanguages(
            AccountPolicy.SpanishLanguageCode,
            AccountPolicy.EnglishLanguageCode);
        AccessAttempt attempt = CreateAttempt(Email, _now);

        _accountRegistrationService.Register(attempt, form);

        Assert.Equal(
            AccountPolicy.EnglishLanguageCode,
            _unitOfWork.AccountRepository.LastAddedAccount?.TermsLanguage);
    }

    [Fact]
    public void Register_BannedNickname_RecordsRegistrationRejected()
    {
        _unitOfWork.BannedWordRepository.NicknameTerms.Add(BannedTerm);
        RegistrationForm form = CreateForm(BannedNickname, Email);
        AccessAttempt attempt = CreateAttempt(Email, _now);
        Action register = () => _accountRegistrationService.Register(attempt, form);

        _ = Record.Exception(register);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[0];
        Assert.Equal(AccessLogResult.RegistrationRejected, accessLog.Result);
    }

    [Fact]
    public void Register_ValidForm_RecordsTheAccount()
    {
        RegistrationForm form = CreateForm(Nickname, Email);
        AccessAttempt attempt = CreateAttempt(Email, _now);

        _accountRegistrationService.Register(attempt, form);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[0];
        Assert.Equal(UnsavedAccountId, accessLog.AccountId);
    }

    [Fact]
    public void VerifyEmail_NoPendingCode_RejectsInvalid()
    {
        AddAccount(Nickname, Email);
        AccessAttempt attempt = CreateAttempt(Email, _now);
        Action verifyEmail = () => _accountRegistrationService.VerifyEmail(attempt, WrongCode);

        Exception? exception = Record.Exception(verifyEmail);

        var rejection = exception as VerificationRejectedException;
        Assert.Equal(VerificationRejection.Invalid, rejection?.Rejection);
    }

    private static AccessAttempt CreateAttempt(string identifier, DateTime occurredAt)
    {
        return new AccessAttempt(identifier, _connection, occurredAt);
    }

    private RegistrationForm CreateFormWithFailingMail()
    {
        _emailSender.WhenForAnyArgs(sender => sender.Send(default!)).Throw(new VerificationEmailException());
        return CreateForm(Nickname, Email);
    }

    private static RegistrationForm CreateForm(string nickname, string email)
    {
        return new RegistrationForm
        {
            Nickname = nickname,
            Email = email,
            Password = StrongPassword,
            BirthDate = _birthDate,
            PreferredLanguage = AccountPolicy.SpanishLanguageCode,
            TermsVersion = TermsOfUse.CurrentVersion,
            TermsLanguage = AccountPolicy.SpanishLanguageCode,
        };
    }

    private static RegistrationForm CreateFormWithLanguages(string preferredLanguage, string termsLanguage)
    {
        return new RegistrationForm
        {
            Nickname = Nickname,
            Email = Email,
            Password = StrongPassword,
            BirthDate = _birthDate,
            PreferredLanguage = preferredLanguage,
            TermsVersion = TermsOfUse.CurrentVersion,
            TermsLanguage = termsLanguage,
        };
    }

    private static RegistrationForm CreateFormWith(DateOnly birthDate, string password, string termsVersion)
    {
        return new RegistrationForm
        {
            Nickname = Nickname,
            Email = Email,
            Password = password,
            BirthDate = birthDate,
            PreferredLanguage = AccountPolicy.SpanishLanguageCode,
            TermsVersion = termsVersion,
            TermsLanguage = AccountPolicy.SpanishLanguageCode,
        };
    }

    private void AddAccount(string nickname, string email)
    {
        Account account = AccountSampleFactory.CreatePending(nickname, email);
        _unitOfWork.AccountRepository.AddAccount(account);
    }

    private (Account Account, VerificationCode Code) AddPendingRegistration()
    {
        Account account = AccountSampleFactory.CreatePending(Nickname, Email);
        _unitOfWork.AccountRepository.AddAccount(account);
        byte[] codeHash = _codeGenerator.Hash(FakeVerificationCodeGenerator.Code);
        var code = VerificationCode.IssueForRegistration(UnsavedAccountId, codeHash, _now);
        _unitOfWork.VerificationCodeRepository.Add(code);
        return (account, code);
    }
}
