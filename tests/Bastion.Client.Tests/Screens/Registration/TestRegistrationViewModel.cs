using System;
using System.Globalization;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts.Login;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Registrations;
using Bastion.Client.Screens;
using Bastion.Client.Screens.Registration;
using Bastion.Client.Tests.Fakes;
using Bastion.Domain.Accounts;
using NSubstitute;
using Xunit;

namespace Bastion.Client.Tests.Screens.Registration;

public sealed class TestRegistrationViewModel
{
    private const string WellFormedNickname = "marta_muros";
    private const string WellFormedEmail = "marta@example.com";
    private const string OtherEmail = "other@example.com";
    private const string StrongPassword = "High-Tower9";
    private const string NicknameInsidePassword = "Tower";
    private const string PasswordWithNickname = WellFormedNickname + "9A";
    private const string PaddedNickname = " " + WellFormedNickname + " ";
    private const string MalformedNickname = "ab";
    private const string MalformedEmail = "marta@";
    private const string SuggestedNickname = "marta_muros_7";
    private const string CurrentTermsVersion = "2026.1";
    private const string NewerTermsVersion = "2026.2";
    private const int OldEnoughBirthYear = 2010;
    private const int SevenYearOldBirthYear = 2019;
    private const int PastAgeLimitBirthYear = 1900;
    private const int AnyBirthMonth = 6;
    private const int AnyBirthDayOfMonth = 15;
    private const int OneRegistration = 1;
    private const int FirstStepNumber = 1;
    private const int ReviewStepNumber = RegistrationViewModel.QuestionCount + 1;
    private const string ShortDatePattern = "d";
    private const string SpanishCultureName = "es-MX";
    private const string WeakPassword = "lowercase";
    private const string MinimumVersion = "0.2.0";
    private const int OneNicknameCheck = 1;
    private const RegistrationProblem ProblemMissingFromEnum = (RegistrationProblem)99;
    private const int NoRegistrations = 0;
    private const int TwoRegistrations = 2;
    private const AnswerField FieldMissingFromEnum = (AnswerField)99;
    private const RegistrationStep StepBeforeFirstQuestion = (RegistrationStep)(-1);
    private const NicknameAvailability AvailabilityMissingFromEnum = (NicknameAvailability)99;

    private static readonly DateTimeOffset _now = new(2026, 11, 23, 18, 0, 0, TimeSpan.Zero);
    private static readonly AnswerField[] _noRejectedFields = [];
    private static readonly string[] _noSuggestions = [];
    private static readonly string[] _suggestedNicknames = [SuggestedNickname];

    private readonly FakeRegistrationClient _registrations = new();
    private readonly INavigator _navigator = Substitute.For<INavigator>();
    private readonly FakeLanguageService _languages = new();
    private readonly ManualTimeProvider _timeProvider = new(_now);
    private readonly RegistrationViewModel _viewModel;

    public TestRegistrationViewModel()
    {
        _viewModel = new RegistrationViewModel(_languages, _registrations, _timeProvider, _navigator);
    }

    [Fact]
    public async Task GoForward_FreeNickname_GoesToEmail()
    {
        await AnswerUpToNickname();
        _viewModel.Nickname = WellFormedNickname;

        await _viewModel.GoForward();

        Assert.Equal(RegistrationStep.Email, _viewModel.CurrentStep);
    }

    [Fact]
    public async Task GoForward_PaddedNickname_ChecksTrimmedNickname()
    {
        await AnswerUpToNickname();
        _viewModel.Nickname = PaddedNickname;

        await _viewModel.GoForward();

        Assert.Equal(WellFormedNickname, _registrations.LastCheckedNickname);
    }

    [Fact]
    public async Task GoForward_TakenNickname_StaysOnNickname()
    {
        await AnswerUpToNickname();
        _viewModel.Nickname = WellFormedNickname;
        _registrations.NicknameCheck = CreateCheck(NicknameAvailability.InUse, _suggestedNicknames);

        await _viewModel.GoForward();

        Assert.Equal(RegistrationStep.Nickname, _viewModel.CurrentStep);
    }

    [Fact]
    public async Task GoForward_TakenNickname_ShowsSuggestions()
    {
        await AnswerUpToNickname();
        _viewModel.Nickname = WellFormedNickname;
        _registrations.NicknameCheck = CreateCheck(NicknameAvailability.InUse, _suggestedNicknames);

        await _viewModel.GoForward();

        Assert.Equal(_suggestedNicknames, _viewModel.NicknameSuggestions);
    }

    [Fact]
    public async Task GoForward_TakenNickname_ShowsNicknameInUse()
    {
        await AnswerUpToNickname();
        _viewModel.Nickname = WellFormedNickname;
        _registrations.NicknameCheck = CreateCheck(NicknameAvailability.InUse, _suggestedNicknames);

        await _viewModel.GoForward();

        Assert.Equal(Strings.RegistrationNicknameInUse, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task GoForward_NotAllowedNickname_ClearsNickname()
    {
        await AnswerUpToNickname();
        _viewModel.Nickname = WellFormedNickname;
        _registrations.NicknameCheck = CreateCheck(NicknameAvailability.NotAllowed, _noSuggestions);

        await _viewModel.GoForward();

        Assert.Empty(_viewModel.Nickname);
    }

    [Fact]
    public async Task GoForward_NicknameInvalidForServer_MarksAnswerError()
    {
        await AnswerUpToNickname();
        _viewModel.Nickname = WellFormedNickname;
        _registrations.NicknameCheck = CreateCheck(NicknameAvailability.Invalid, _noSuggestions);

        await _viewModel.GoForward();

        Assert.True(_viewModel.HasAnswerError);
    }

    [Fact]
    public async Task GoForward_NicknameCheckUnreachable_GoesToEmail()
    {
        await AnswerUpToNickname();
        _viewModel.Nickname = WellFormedNickname;
        _registrations.NicknameCheckFailure = new ServerUnreachableException();

        await _viewModel.GoForward();

        Assert.Equal(RegistrationStep.Email, _viewModel.CurrentStep);
    }

    [Fact]
    public async Task GoForward_UnknownAvailability_ThrowsArgumentOutOfRangeException()
    {
        await AnswerUpToNickname();
        _viewModel.Nickname = WellFormedNickname;
        _registrations.NicknameCheck = CreateCheck(AvailabilityMissingFromEnum, _noSuggestions);

        Func<Task> goForward = _viewModel.GoForward;

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(goForward);
    }

    [Fact]
    public void Constructor_NewQuestionnaire_StartsOnBirthDate()
    {
        var viewModel = new RegistrationViewModel(_languages, _registrations, _timeProvider, _navigator);

        Assert.Equal(RegistrationStep.BirthDate, viewModel.CurrentStep);
    }

    [Fact]
    public async Task GoForward_SevenYearOld_OpensUnderAgeDialog()
    {
        AnswerBirthDate(SevenYearOldBirthYear);

        await _viewModel.GoForward();

        Assert.True(_viewModel.IsUnderAgeDialogOpen);
    }

    [Fact]
    public async Task GoForward_SevenYearOld_ForgetsBirthYear()
    {
        AnswerBirthDate(SevenYearOldBirthYear);

        await _viewModel.GoForward();

        Assert.Equal(string.Empty, _viewModel.BirthYearText);
    }

    [Fact]
    public async Task ShowLoginAfterUnderAge_SevenYearOld_ShowsLogin()
    {
        AnswerBirthDate(SevenYearOldBirthYear);
        await _viewModel.GoForward();

        _viewModel.ShowLoginAfterUnderAge();

        _navigator.Received(1).ShowLogin();
    }

    [Fact]
    public async Task GoForward_BirthYearPastAgeLimit_MarksAnswerError()
    {
        AnswerBirthDate(PastAgeLimitBirthYear);

        await _viewModel.GoForward();

        Assert.True(_viewModel.HasAnswerError);
    }

    [Theory]
    [InlineData(2027)]
    [InlineData(9995)]
    [InlineData(10000)]
    public async Task GoForward_BirthYearAfterThisYear_MarksAnswerError(int birthYear)
    {
        AnswerBirthDate(birthYear);

        await _viewModel.GoForward();

        Assert.True(_viewModel.HasAnswerError);
    }

    [Fact]
    public async Task GoForward_MalformedNickname_StaysOnNickname()
    {
        await AnswerUpToNickname();
        _viewModel.Nickname = MalformedNickname;

        await _viewModel.GoForward();

        Assert.Equal(RegistrationStep.Nickname, _viewModel.CurrentStep);
    }

    [Fact]
    public async Task GoForward_MalformedNickname_MarksAnswerError()
    {
        await AnswerUpToNickname();
        _viewModel.Nickname = MalformedNickname;

        await _viewModel.GoForward();

        Assert.True(_viewModel.HasAnswerError);
    }

    [Fact]
    public async Task GoForward_PasswordWithNickname_ClearsPassword()
    {
        await AnswerPasswordWithNickname();

        await _viewModel.GoForward();

        Assert.Equal(string.Empty, _viewModel.Password);
    }

    [Fact]
    public async Task GoForward_PasswordWithNickname_ClearsPasswordConfirmation()
    {
        await AnswerPasswordWithNickname();

        await _viewModel.GoForward();

        Assert.Equal(string.Empty, _viewModel.PasswordConfirmation);
    }

    [Fact]
    public void Password_WithNickname_IsNotFreeOfPersonalData()
    {
        _viewModel.Nickname = WellFormedNickname;

        _viewModel.Password = PasswordWithNickname;

        Assert.False(_viewModel.IsPasswordFreeOfPersonalData);
    }

    [Fact]
    public async Task GoForward_AllAnswered_ReachesReview()
    {
        await AnswerUpToTerms();
        _viewModel.HasAcceptedTerms = true;

        await _viewModel.GoForward();

        Assert.Equal(RegistrationStep.Review, _viewModel.CurrentStep);
    }

    [Fact]
    public async Task GoForward_ChangedNicknameInsidePassword_AsksPasswordAgain()
    {
        await AnswerAllQuestions();
        ChangeNickname(NicknameInsidePassword);

        await _viewModel.GoForward();

        Assert.Equal(RegistrationStep.Password, _viewModel.CurrentStep);
    }

    [Fact]
    public async Task GoForward_MalformedNicknameLeftBehind_ReturnsToNickname()
    {
        await AnswerAllQuestions();
        ChangeNickname(MalformedNickname);
        _viewModel.GoBack();

        await _viewModel.GoForward();

        Assert.Equal(RegistrationStep.Nickname, _viewModel.CurrentStep);
    }

    [Fact]
    public async Task GoForward_ChangedEmail_ReturnsToReview()
    {
        await AnswerAllQuestions();
        _viewModel.ChangeAnswer(RegistrationStep.Email);
        _viewModel.Email = OtherEmail;

        await _viewModel.GoForward();

        Assert.Equal(RegistrationStep.Review, _viewModel.CurrentStep);
    }

    [Fact]
    public async Task ChangeAnswer_Review_ThrowsArgumentOutOfRangeException()
    {
        await AnswerAllQuestions();

        Action changeAnswer = () => _viewModel.ChangeAnswer(RegistrationStep.Review);

        Assert.Throws<ArgumentOutOfRangeException>(changeAnswer);
    }

    [Fact]
    public async Task ChangeAnswer_StepBeforeFirstQuestion_ThrowsArgumentOutOfRangeException()
    {
        await AnswerAllQuestions();

        Action changeAnswer = () => _viewModel.ChangeAnswer(StepBeforeFirstQuestion);

        Assert.Throws<ArgumentOutOfRangeException>(changeAnswer);
    }

    [Fact]
    public void Constructor_NewQuestionnaire_CaptionShowsFirstStep()
    {
        string expectedCaption = string.Format(
            CultureInfo.CurrentCulture,
            Strings.RegistrationStepFormat,
            FirstStepNumber,
            RegistrationViewModel.QuestionCount);

        var viewModel = new RegistrationViewModel(_languages, _registrations, _timeProvider, _navigator);

        Assert.Equal(expectedCaption, viewModel.StepCaption);
    }

    [Fact]
    public async Task GoForward_AllAnswered_CaptionShowsReview()
    {
        await AnswerUpToTerms();
        _viewModel.HasAcceptedTerms = true;

        await _viewModel.GoForward();

        Assert.Equal(Strings.RegistrationReviewCaption, _viewModel.StepCaption);
    }

    [Fact]
    public async Task GoForward_AllAnswered_ShowsReviewedBirthDate()
    {
        var birthDate = new DateOnly(OldEnoughBirthYear, AnyBirthMonth, AnyBirthDayOfMonth);
        string expectedBirthDate = birthDate.ToString(ShortDatePattern, CultureInfo.CurrentCulture);
        await AnswerUpToTerms();
        _viewModel.HasAcceptedTerms = true;

        await _viewModel.GoForward();

        Assert.Equal(expectedBirthDate, _viewModel.ReviewedBirthDate);
    }

    [Fact]
    public async Task GoForward_AllAnswered_LeavesQuestions()
    {
        await AnswerUpToTerms();
        _viewModel.HasAcceptedTerms = true;

        await _viewModel.GoForward();

        Assert.False(_viewModel.IsQuestionStep);
    }

    [Fact]
    public async Task GoForward_MalformedNickname_ShowsInvalidAnswer()
    {
        await AnswerUpToNickname();
        _viewModel.Nickname = MalformedNickname;

        await _viewModel.GoForward();

        Assert.True(_viewModel.IsInvalidAnswerShown);
    }

    [Fact]
    public async Task CreateAccount_NicknameInUse_HidesInvalidAnswer()
    {
        await ReachReviewWithNicknameInUse();

        await _viewModel.CreateAccount();

        Assert.False(_viewModel.IsInvalidAnswerShown);
    }

    [Fact]
    public async Task GoForward_MalformedNicknameAfterNicknameInUse_ShowsInvalidAnswer()
    {
        await ReachReviewWithNicknameInUse();
        await _viewModel.CreateAccount();
        _viewModel.Nickname = MalformedNickname;

        await _viewModel.GoForward();

        Assert.True(_viewModel.IsInvalidAnswerShown);
    }

    [Fact]
    public async Task CreateAccount_SpanishChosenAtLogin_SendsAccountLanguageCodes()
    {
        _languages.ChangeLanguage(LanguageCatalog.FindByCultureName(SpanishCultureName).GetValue());
        await AnswerAllQuestions();
        (string, string) expectedLanguages = (AccountPolicy.SpanishLanguageCode, AccountPolicy.SpanishLanguageCode);

        await _viewModel.CreateAccount();

        AccountRegistration? registration = _registrations.LastRegistration;
        Assert.Equal(expectedLanguages, (registration?.PreferredLanguage, registration?.TermsLanguage));
    }

    [Fact]
    public async Task CreateAccount_OutdatedTerms_StaysOnReview()
    {
        await AnswerAllQuestions();
        RejectRegistration(CreateOutdatedTermsRejection());

        await _viewModel.CreateAccount();

        Assert.Equal(RegistrationStep.Review, _viewModel.CurrentStep);
    }

    [Fact]
    public async Task CreateAccount_OutdatedTerms_AsksToUpdateTheGame()
    {
        await AnswerAllQuestions();
        RejectRegistration(CreateOutdatedTermsRejection());

        await _viewModel.CreateAccount();

        Assert.Equal(Strings.RegistrationTermsOutdated, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task CreateAccount_CodeNotSent_ShowsVerificationAsNotSent()
    {
        await AnswerAllQuestions();
        _registrations.RegistrationDelivery = VerificationCodeDelivery.NotSent;

        await _viewModel.CreateAccount();

        _navigator.Received(1).ShowEmailVerification(
            Arg.Is<PendingAccount>(account => account.VerificationCodeDelivery == VerificationCodeDelivery.NotSent));
    }

    [Fact]
    public async Task CreateAccount_EmailInUse_OpensEmailInUseDialog()
    {
        await OpenEmailInUseDialog();

        Assert.True(_viewModel.IsEmailInUseDialogOpen);
    }

    [Fact]
    public async Task CreateAccount_EmailInUse_ReturnsToEmail()
    {
        await OpenEmailInUseDialog();

        Assert.Equal(RegistrationStep.Email, _viewModel.CurrentStep);
    }

    [Fact]
    public async Task CreateAccount_ServerUnreachable_OpensServerUnreachableDialog()
    {
        await ReachReviewWithServerUnreachable();
        (bool, string, string) expectedDialog = (
            true,
            nameof(Strings.DialogServerUnreachableTitle),
            nameof(Strings.DialogServerUnreachableMessage));

        await _viewModel.CreateAccount();

        Assert.Equal(
            expectedDialog,
            (_viewModel.IsServerFailureDialogOpen, _viewModel.DialogTitleKey, _viewModel.DialogMessageKey));
    }

    [Fact]
    public async Task CreateAccount_ServerError_OpensDialogWithoutRetry()
    {
        await AnswerAllQuestions();
        _registrations.RegistrationFailure = new ServerErrorException();
        (bool, bool) expectedDialog = (true, false);

        await _viewModel.CreateAccount();

        Assert.Equal(expectedDialog, (_viewModel.IsServerFailureDialogOpen, _viewModel.CanRetry));
    }

    [Fact]
    public async Task CreateAccount_NicknameNotAllowed_ClearsNickname()
    {
        await AnswerAllQuestions();
        RejectRegistration(CreateRejection(RegistrationProblem.NicknameNotAllowed));
        (RegistrationStep, string) expectedAnswer = (RegistrationStep.Nickname, string.Empty);

        await _viewModel.CreateAccount();

        Assert.Equal(expectedAnswer, (_viewModel.CurrentStep, _viewModel.Nickname));
    }

    [Fact]
    public async Task CreateAccount_NicknameNotAllowed_ShowsNicknameNotAllowed()
    {
        await AnswerAllQuestions();
        RejectRegistration(CreateRejection(RegistrationProblem.NicknameNotAllowed));
        (NoticeTone, string) expectedNotice = (NoticeTone.Warning, Strings.RegistrationNicknameNotAllowed);

        await _viewModel.CreateAccount();

        Assert.Equal(expectedNotice, (_viewModel.NoticeTone, _viewModel.NoticeMessage));
    }

    [Fact]
    public async Task CreateAccount_NicknameInUse_ShowsNicknameInUse()
    {
        await ReachReviewWithNicknameInUse();
        (NoticeTone, string) expectedNotice = (NoticeTone.Warning, Strings.RegistrationNicknameInUse);

        await _viewModel.CreateAccount();

        Assert.Equal(expectedNotice, (_viewModel.NoticeTone, _viewModel.NoticeMessage));
    }

    [Fact]
    public async Task CreateAccount_ProblemMissingFromEnum_ThrowsArgumentOutOfRangeException()
    {
        await AnswerAllQuestions();
        RejectRegistration(CreateRejection(ProblemMissingFromEnum));
        Func<Task> createAccount = _viewModel.CreateAccount;

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(createAccount);
    }

    [Fact]
    public async Task GoForward_MismatchedConfirmation_ShowsPasswordMismatch()
    {
        await AnswerUpToPassword();
        _viewModel.Password = StrongPassword;
        _viewModel.PasswordConfirmation = StrongPassword + StrongPassword;
        (NoticeTone, string) expectedNotice = (NoticeTone.Warning, Strings.RegistrationPasswordMismatch);

        await _viewModel.GoForward();

        Assert.Equal(expectedNotice, (_viewModel.NoticeTone, _viewModel.NoticeMessage));
    }

    [Fact]
    public async Task GoForward_WeakPassword_ShowsPasswordWeak()
    {
        await AnswerUpToPassword();
        _viewModel.Password = WeakPassword;
        _viewModel.PasswordConfirmation = WeakPassword;
        (NoticeTone, string) expectedNotice = (NoticeTone.Warning, Strings.RegistrationPasswordWeak);

        await _viewModel.GoForward();

        Assert.Equal(expectedNotice, (_viewModel.NoticeTone, _viewModel.NoticeMessage));
    }

    [Theory]
    [InlineData("1", "12", "2026")]
    [InlineData("30", "2", "2010")]
    [InlineData("31", "4", "2010")]
    [InlineData("0", "6", "2010")]
    [InlineData("15", "13", "2010")]
    [InlineData("", "6", "2010")]
    public async Task GoForward_ImpossibleOrFutureBirthDate_MarksAnswerError(string dayOfMonth, string month, string year)
    {
        await _viewModel.GoForward();
        _viewModel.BirthDayOfMonthText = dayOfMonth;
        _viewModel.BirthMonthText = month;
        _viewModel.BirthYearText = year;

        await _viewModel.GoForward();

        Assert.True(_viewModel.HasAnswerError);
    }

    [Fact]
    public async Task GoForward_SevenYearOldFromReview_ForgetsNicknameAndEmail()
    {
        await AnswerAllQuestions();
        _viewModel.ChangeAnswer(RegistrationStep.BirthDate);
        _viewModel.BirthYearText = ToText(SevenYearOldBirthYear);
        (string, string) expectedAnswers = (string.Empty, string.Empty);

        await _viewModel.GoForward();

        Assert.Equal(expectedAnswers, (_viewModel.Nickname, _viewModel.Email));
    }

    [Theory]
    [InlineData("20a1x0", "2010")]
    [InlineData("201099", "2010")]
    [InlineData(" 2010 ", "2010")]
    public void BirthYearText_TypedText_KeepsFourDigits(string typedText, string expectedYearText)
    {
        _viewModel.BirthYearText = typedText;

        Assert.Equal(expectedYearText, _viewModel.BirthYearText);
    }

    [Theory]
    [InlineData("123", "12")]
    [InlineData("1a", "1")]
    public void BirthDayOfMonthText_TypedText_KeepsTwoDigits(string typedText, string expectedDayText)
    {
        _viewModel.BirthDayOfMonthText = typedText;

        Assert.Equal(expectedDayText, _viewModel.BirthDayOfMonthText);
    }

    [Fact]
    public async Task CreateAccount_OutdatedTerms_DisablesCreateAccount()
    {
        await AnswerAllQuestions();
        RejectRegistration(CreateOutdatedTermsRejection());

        await _viewModel.CreateAccount();

        Assert.False(_viewModel.CanCreateAccount);
    }

    [Fact]
    public async Task CreateAccount_AfterOutdatedTerms_DoesNotSendAgain()
    {
        await AnswerAllQuestions();
        RejectRegistration(CreateOutdatedTermsRejection());
        await _viewModel.CreateAccount();

        await _viewModel.CreateAccount();

        Assert.Equal(OneRegistration, _registrations.RegisterCount);
    }

    [Fact]
    public async Task AskToDiscardRegistration_WhileCreatingAccount_KeepsDiscardDialogClosed()
    {
        await AnswerAllQuestions();
        _registrations.HoldsRequests = true;
        Task accountCreation = _viewModel.CreateAccount();
        await _registrations.RequestStarted.Task;

        _viewModel.AskToDiscardRegistration();
        _registrations.RequestRelease.SetResult();
        await accountCreation;

        Assert.False(_viewModel.IsDiscardDialogOpen);
    }

    [Fact]
    public void HasOpenDialog_NoDialogOpen_ReturnsFalse()
    {
        bool hasOpenDialog = _viewModel.HasOpenDialog();

        Assert.False(hasOpenDialog);
    }

    [Fact]
    public void HasOpenDialog_DiscardDialogOpen_ReturnsTrue()
    {
        _viewModel.AskToDiscardRegistration();

        bool hasOpenDialog = _viewModel.HasOpenDialog();

        Assert.True(hasOpenDialog);
    }

    [Fact]
    public async Task HasOpenDialog_EmailInUseDialogOpen_ReturnsTrue()
    {
        await OpenEmailInUseDialog();

        bool hasOpenDialog = _viewModel.HasOpenDialog();

        Assert.True(hasOpenDialog);
    }

    [Fact]
    public async Task HasOpenDialog_ServerFailureDialogOpen_ReturnsTrue()
    {
        await ReachReviewWithServerUnreachable();
        await _viewModel.CreateAccount();

        bool hasOpenDialog = _viewModel.HasOpenDialog();

        Assert.True(hasOpenDialog);
    }

    [Fact]
    public async Task HasOpenDialog_UnderAgeDialogOpen_ReturnsTrue()
    {
        AnswerBirthDate(SevenYearOldBirthYear);
        await _viewModel.GoForward();

        bool hasOpenDialog = _viewModel.HasOpenDialog();

        Assert.True(hasOpenDialog);
    }

    [Fact]
    public async Task HasOpenDialog_OutcomeUnknownDialogOpen_ReturnsTrue()
    {
        await AnswerAllQuestions();
        _registrations.RegistrationFailure = new ConnectionLostException();
        await _viewModel.CreateAccount();

        bool hasOpenDialog = _viewModel.HasOpenDialog();

        Assert.True(hasOpenDialog);
    }

    [Fact]
    public void CloseOpenDialog_DiscardDialogOpen_ClosesDiscardDialog()
    {
        _viewModel.AskToDiscardRegistration();
        (bool, bool) expectedClosing = (true, false);

        bool wasDialogOpen = _viewModel.CloseOpenDialog();

        Assert.Equal(expectedClosing, (wasDialogOpen, _viewModel.IsDiscardDialogOpen));
    }

    [Fact]
    public void CloseOpenDialog_NoDialogOpen_ReturnsFalse()
    {
        bool wasDialogOpen = _viewModel.CloseOpenDialog();

        Assert.False(wasDialogOpen);
    }

    [Fact]
    public async Task CloseOpenDialog_EmailInUseDialogOpen_ClosesEmailInUseDialog()
    {
        await OpenEmailInUseDialog();

        _viewModel.CloseOpenDialog();

        Assert.False(_viewModel.IsEmailInUseDialogOpen);
    }

    [Fact]
    public async Task CloseOpenDialog_UnderAgeDialogOpen_ShowsLogin()
    {
        AnswerBirthDate(SevenYearOldBirthYear);
        await _viewModel.GoForward();

        _viewModel.CloseOpenDialog();

        _navigator.Received(1).ShowLogin();
    }

    [Fact]
    public async Task CreateAccount_FromReview_ShowsVerificationForEmail()
    {
        await AnswerAllQuestions();

        await _viewModel.CreateAccount();

        _navigator.Received(1).ShowEmailVerification(
            Arg.Is<PendingAccount>(account => account.Identifier == WellFormedEmail));
    }

    [Theory]
    [InlineData("rival@example.com")]
    [InlineData("a.villalobos@correo-universitario.uv.mx")]
    public async Task CreateAccount_EnglishOrSpanishEmail_SendsSameEmail(string email)
    {
        await AnswerAllQuestions();
        _viewModel.ChangeAnswer(RegistrationStep.Email);
        _viewModel.Email = email;
        await _viewModel.GoForward();

        await _viewModel.CreateAccount();

        Assert.Equal(email, _registrations.LastRegistration?.Email);
    }

    [Fact]
    public async Task CreateAccount_PaddedNickname_SendsTrimmedNickname()
    {
        await AnswerAllQuestions();
        ChangeNickname(PaddedNickname);
        await _viewModel.GoForward();

        await _viewModel.CreateAccount();

        Assert.Equal(WellFormedNickname, _registrations.LastRegistration?.Nickname);
    }

    [Theory]
    [InlineData("rival_one")]
    [InlineData("peón_ñandú")]
    public async Task CreateAccount_EnglishOrSpanishNickname_SendsSameNickname(string nickname)
    {
        await AnswerAllQuestions();
        ChangeNickname(nickname);
        await _viewModel.GoForward();

        await _viewModel.CreateAccount();

        Assert.Equal(nickname, _registrations.LastRegistration?.Nickname);
    }

    [Fact]
    public async Task CreateAccount_BeforeReview_DoesNotContactServer()
    {
        await _viewModel.CreateAccount();

        Assert.Equal(NoRegistrations, _registrations.RegisterCount);
    }

    [Fact]
    public async Task CreateAccount_NicknameInUse_ReturnsToNickname()
    {
        await ReachReviewWithNicknameInUse();

        await _viewModel.CreateAccount();

        Assert.Equal(RegistrationStep.Nickname, _viewModel.CurrentStep);
    }

    [Fact]
    public async Task CreateAccount_NicknameInUse_OffersNicknameSuggestions()
    {
        await ReachReviewWithNicknameInUse();

        await _viewModel.CreateAccount();

        Assert.Equal(_suggestedNicknames, _viewModel.NicknameSuggestions);
    }

    [Fact]
    public async Task GoForward_SuggestionAfterNicknameInUse_ReturnsToReview()
    {
        await ReachReviewWithNicknameInUse();
        await _viewModel.CreateAccount();
        _viewModel.PickNicknameSuggestion(SuggestedNickname);

        await _viewModel.GoForward();

        Assert.Equal(RegistrationStep.Review, _viewModel.CurrentStep);
    }

    [Fact]
    public async Task CreateAccount_InvalidBirthDateAndEmail_ReturnsToBirthDate()
    {
        await AnswerAllQuestions();
        AnswerField[] rejectedFields = [AnswerField.Email, AnswerField.BirthDate];
        var rejection = new RegistrationRejection
        {
            Problem = RegistrationProblem.InvalidData,
            RejectedFields = rejectedFields,
            NicknameSuggestions = _noSuggestions,
            CurrentTermsVersion = CurrentTermsVersion,
        };
        RejectRegistration(rejection);

        await _viewModel.CreateAccount();

        Assert.Equal(RegistrationStep.BirthDate, _viewModel.CurrentStep);
    }

    [Fact]
    public async Task CreateAccount_PreferredLanguageRejected_ReturnsToTerms()
    {
        await AnswerAllQuestions();
        AnswerField[] rejectedFields = [AnswerField.PreferredLanguage];
        var rejection = new RegistrationRejection
        {
            Problem = RegistrationProblem.InvalidData,
            RejectedFields = rejectedFields,
            NicknameSuggestions = _noSuggestions,
            CurrentTermsVersion = CurrentTermsVersion,
        };
        RejectRegistration(rejection);

        await _viewModel.CreateAccount();

        Assert.Equal(RegistrationStep.Terms, _viewModel.CurrentStep);
    }

    [Fact]
    public async Task CreateAccount_FieldMissingFromEnum_ThrowsArgumentOutOfRangeException()
    {
        await AnswerAllQuestions();
        AnswerField[] rejectedFields = [FieldMissingFromEnum];
        var rejection = new RegistrationRejection
        {
            Problem = RegistrationProblem.InvalidData,
            RejectedFields = rejectedFields,
            NicknameSuggestions = _noSuggestions,
            CurrentTermsVersion = CurrentTermsVersion,
        };
        RejectRegistration(rejection);

        Func<Task> createAccount = _viewModel.CreateAccount;

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(createAccount);
    }

    [Fact]
    public async Task CreateAccount_ConnectionLost_OpensOutcomeUnknownDialog()
    {
        await AnswerAllQuestions();
        _registrations.RegistrationFailure = new ConnectionLostException();

        await _viewModel.CreateAccount();

        Assert.True(_viewModel.IsOutcomeUnknownDialogOpen);
    }

    [Fact]
    public async Task CreateAccount_ServerError_ReturnsToPassword()
    {
        await AnswerAllQuestions();
        _registrations.RegistrationFailure = new ServerErrorException();

        await _viewModel.CreateAccount();

        Assert.Equal(RegistrationStep.Password, _viewModel.CurrentStep);
    }

    [Fact]
    public async Task CreateAccount_ServerError_ClearsPassword()
    {
        await AnswerAllQuestions();
        _registrations.RegistrationFailure = new ServerErrorException();

        await _viewModel.CreateAccount();

        Assert.Equal(string.Empty, _viewModel.Password);
    }

    [Fact]
    public async Task CreateAccount_ServerUnreachable_OffersRetry()
    {
        await ReachReviewWithServerUnreachable();

        await _viewModel.CreateAccount();

        Assert.True(_viewModel.CanRetry);
    }

    [Fact]
    public void AccountLanguageNote_SpanishChosenAtLogin_NamesSpanish()
    {
        SupportedLanguage spanish = LanguageCatalog.FindByCultureName(SpanishCultureName).GetValue();
        _languages.ChangeLanguage(spanish);

        string note = _viewModel.AccountLanguageNote;

        Assert.Contains(spanish.DisplayName, note, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StepNumber_AllAnswered_GoesPastLastQuestion()
    {
        await AnswerAllQuestions();

        int stepNumber = _viewModel.StepNumber;

        Assert.Equal(ReviewStepNumber, stepNumber);
    }

    [Fact]
    public async Task GoBack_OnNickname_ReturnsToBirthDate()
    {
        await AnswerUpToNickname();

        _viewModel.GoBack();

        Assert.Equal(RegistrationStep.BirthDate, _viewModel.CurrentStep);
    }

    [Fact]
    public void GoBack_OnBirthDate_StaysOnBirthDate()
    {
        _viewModel.GoBack();

        Assert.Equal(RegistrationStep.BirthDate, _viewModel.CurrentStep);
    }

    [Fact]
    public void AskToDiscardRegistration_WhileAnswering_OpensDiscardDialog()
    {
        _viewModel.AskToDiscardRegistration();

        Assert.True(_viewModel.IsDiscardDialogOpen);
    }

    [Fact]
    public void KeepEditing_DiscardDialogOpen_ClosesDiscardDialog()
    {
        _viewModel.AskToDiscardRegistration();

        _viewModel.KeepEditing();

        Assert.False(_viewModel.IsDiscardDialogOpen);
    }

    [Fact]
    public void DiscardRegistration_DiscardDialogOpen_ShowsLogin()
    {
        _viewModel.AskToDiscardRegistration();

        _viewModel.DiscardRegistration();

        _navigator.Received(1).ShowLogin();
    }

    [Fact]
    public async Task LogInInstead_EmailInUse_ReturnsToLoginWithEmail()
    {
        await OpenEmailInUseDialog();

        _viewModel.LogInInstead();

        _navigator.Received(1).ReturnToLogin(WellFormedEmail);
    }

    [Fact]
    public async Task CloseEmailInUseDialog_EmailInUse_ClosesEmailInUseDialog()
    {
        await OpenEmailInUseDialog();

        _viewModel.CloseEmailInUseDialog();

        Assert.False(_viewModel.IsEmailInUseDialogOpen);
    }

    [Fact]
    public async Task ShowLoginAfterUnknownOutcome_ConnectionLost_ReturnsToLoginWithEmail()
    {
        await AnswerAllQuestions();
        _registrations.RegistrationFailure = new ConnectionLostException();
        await _viewModel.CreateAccount();

        _viewModel.ShowLoginAfterUnknownOutcome();

        _navigator.Received(1).ReturnToLogin(WellFormedEmail);
    }

    [Fact]
    public async Task RetryCreateAccount_ServerUnreachable_SendsAgain()
    {
        await ReachReviewWithServerUnreachable();
        await _viewModel.CreateAccount();

        await _viewModel.RetryCreateAccount();

        Assert.Equal(TwoRegistrations, _registrations.RegisterCount);
    }

    [Fact]
    public async Task CloseServerFailureDialog_ServerUnreachable_ClosesServerFailureDialog()
    {
        await ReachReviewWithServerUnreachable();
        await _viewModel.CreateAccount();

        _viewModel.CloseServerFailureDialog();

        Assert.False(_viewModel.IsServerFailureDialogOpen);
    }

    [Fact]
    public async Task CloseEmailInUseDialog_EmailInUse_HidesInvalidAnswer()
    {
        await OpenEmailInUseDialog();

        _viewModel.CloseEmailInUseDialog();

        Assert.False(_viewModel.IsInvalidAnswerShown);
    }

    [Fact]
    public async Task CloseServerFailureDialog_ServerError_DoesNotMarkAnswerError()
    {
        await AnswerAllQuestions();
        _registrations.RegistrationFailure = new ServerErrorException();
        await _viewModel.CreateAccount();

        _viewModel.CloseServerFailureDialog();

        Assert.False(_viewModel.HasAnswerError);
    }

    [Fact]
    public async Task Nickname_TypedAfterNicknameInUse_ClearsNotice()
    {
        await AnswerNicknameInUse();

        _viewModel.Nickname = SuggestedNickname;

        Assert.False(_viewModel.HasNotice);
    }

    [Fact]
    public async Task Nickname_TypedAfterNicknameInUse_ClearsSuggestions()
    {
        await AnswerNicknameInUse();

        _viewModel.Nickname = SuggestedNickname;

        Assert.False(_viewModel.HasNicknameSuggestions);
    }

    [Fact]
    public async Task Nickname_SameNicknameAgain_KeepsSuggestions()
    {
        await AnswerNicknameInUse();
        string nicknameInUse = _viewModel.Nickname;

        _viewModel.Nickname = nicknameInUse;

        Assert.True(_viewModel.HasNicknameSuggestions);
    }

    [Fact]
    public async Task Nickname_TypedAfterMalformedNickname_ClearsAnswerError()
    {
        await AnswerUpToNickname();
        _viewModel.Nickname = MalformedNickname;
        await _viewModel.GoForward();

        _viewModel.Nickname = WellFormedNickname;

        Assert.False(_viewModel.HasAnswerError);
    }

    [Fact]
    public async Task PickNicknameSuggestion_NicknameInUse_AnswersWithSuggestion()
    {
        await AnswerNicknameInUse();

        _viewModel.PickNicknameSuggestion(SuggestedNickname);

        Assert.Equal(SuggestedNickname, _viewModel.Nickname);
    }

    [Fact]
    public async Task GoBack_NicknameInUse_ClearsSuggestions()
    {
        await AnswerNicknameInUse();

        _viewModel.GoBack();

        Assert.False(_viewModel.HasNicknameSuggestions);
    }

    [Fact]
    public async Task GoBack_NicknameInUse_ClearsNotice()
    {
        await AnswerNicknameInUse();

        _viewModel.GoBack();

        Assert.False(_viewModel.HasNotice);
    }

    [Fact]
    public async Task GoBack_MalformedNickname_ClearsAnswerError()
    {
        await AnswerUpToNickname();
        _viewModel.Nickname = MalformedNickname;
        await _viewModel.GoForward();

        _viewModel.GoBack();

        Assert.False(_viewModel.HasAnswerError);
    }

    [Fact]
    public async Task GoForward_ChangedNicknameInsidePassword_ExplainsPassword()
    {
        await AnswerAllQuestions();
        ChangeNickname(NicknameInsidePassword);

        await _viewModel.GoForward();

        Assert.Equal(Strings.RegistrationPasswordWeak, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task ChangeAnswer_OutdatedTerms_ClearsNotice()
    {
        await AnswerAllQuestions();
        RegistrationRejection rejection = CreateOutdatedTermsRejection();
        RejectRegistration(rejection);
        await _viewModel.CreateAccount();

        _viewModel.ChangeAnswer(RegistrationStep.Email);

        Assert.False(_viewModel.HasNotice);
    }

    [Fact]
    public async Task GoForward_BackToReviewWithOutdatedTerms_AsksToUpdateTheGame()
    {
        await AnswerAllQuestions();
        RegistrationRejection rejection = CreateOutdatedTermsRejection();
        RejectRegistration(rejection);
        await _viewModel.CreateAccount();
        _viewModel.ChangeAnswer(RegistrationStep.Email);

        await _viewModel.GoForward();

        Assert.Equal(Strings.RegistrationTermsOutdated, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task CreateButtonTextKey_WhileCreatingAccount_SaysItIsCreating()
    {
        await AnswerAllQuestions();
        _registrations.HoldsRequests = true;
        Task registration = _viewModel.CreateAccount();
        await _registrations.RequestStarted.Task;

        string buttonTextKey = _viewModel.CreateButtonTextKey;
        _registrations.RequestRelease.SetResult();
        await registration;

        Assert.Equal(nameof(Strings.RegistrationCreateButtonBusy), buttonTextKey);
    }

    [Fact]
    public async Task CreateAccount_OutdatedClient_AsksToInstallTheNewVersion()
    {
        await AnswerAllQuestions();
        var cause = new InvalidOperationException();
        _registrations.RegistrationFailure = new OutdatedClientException(MinimumVersion, cause);

        await _viewModel.CreateAccount();

        Assert.Equal(Strings.LoginClientOutdated, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task IsIdle_WhileCheckingNickname_ReturnsFalse()
    {
        await AnswerUpToNickname();
        _viewModel.Nickname = WellFormedNickname;
        _registrations.HoldsRequests = true;
        Task check = _viewModel.GoForward();
        await _registrations.RequestStarted.Task;

        bool isIdle = _viewModel.IsIdle;
        _registrations.RequestRelease.SetResult();
        await check;

        Assert.False(isIdle);
    }

    [Fact]
    public async Task GoForward_TwiceWhileCheckingNickname_ChecksItOnce()
    {
        await AnswerUpToNickname();
        _viewModel.Nickname = WellFormedNickname;
        _registrations.HoldsRequests = true;
        Task firstAdvance = _viewModel.GoForward();
        await _registrations.RequestStarted.Task;

        Task secondAdvance = _viewModel.GoForward();
        _registrations.RequestRelease.SetResult();
        await firstAdvance;
        await secondAdvance;

        Assert.Equal(OneNicknameCheck, _registrations.CheckNicknameCount);
    }

    [Fact]
    public async Task GoForward_TermsNotAccepted_StaysOnTerms()
    {
        await AnswerUpToTerms();

        await _viewModel.GoForward();

        Assert.Equal(RegistrationStep.Terms, _viewModel.CurrentStep);
    }

    [Fact]
    public async Task GoForward_MalformedEmail_StaysOnEmail()
    {
        await AnswerUpToNickname();
        _viewModel.Nickname = WellFormedNickname;
        await _viewModel.GoForward();
        _viewModel.Email = MalformedEmail;

        await _viewModel.GoForward();

        Assert.Equal(RegistrationStep.Email, _viewModel.CurrentStep);
    }

    [Fact]
    public async Task CreateAccount_FromReview_SendsTheAcceptedTermsVersion()
    {
        await AnswerAllQuestions();

        await _viewModel.CreateAccount();

        Assert.Equal(TermsOfUse.CurrentVersion, _registrations.LastRegistration?.TermsVersion);
    }

    [Fact]
    public async Task CreateAccount_FromReview_SendsTheBirthDate()
    {
        await AnswerAllQuestions();
        var expectedBirthDate = new DateOnly(OldEnoughBirthYear, AnyBirthMonth, AnyBirthDayOfMonth);

        await _viewModel.CreateAccount();

        Assert.Equal(expectedBirthDate, _registrations.LastRegistration?.BirthDate);
    }

    [Fact]
    public async Task CreateAccount_InvalidData_ShowsInvalidData()
    {
        await AnswerAllQuestions();
        AnswerField[] rejectedFields = [AnswerField.Email];
        var rejection = new RegistrationRejection
        {
            Problem = RegistrationProblem.InvalidData,
            RejectedFields = rejectedFields,
            NicknameSuggestions = _noSuggestions,
            CurrentTermsVersion = CurrentTermsVersion,
        };
        RejectRegistration(rejection);

        await _viewModel.CreateAccount();

        Assert.Equal(Strings.RegistrationInvalidData, _viewModel.NoticeMessage);
    }

    private async Task AnswerNicknameInUse()
    {
        await AnswerUpToNickname();
        _viewModel.Nickname = WellFormedNickname;
        _registrations.NicknameCheck = CreateCheck(NicknameAvailability.InUse, _suggestedNicknames);
        await _viewModel.GoForward();
    }

    private async Task AnswerPasswordWithNickname()
    {
        await AnswerUpToPassword();
        _viewModel.Password = PasswordWithNickname;
        _viewModel.PasswordConfirmation = PasswordWithNickname;
    }

    private async Task AnswerUpToPassword()
    {
        await AnswerUpToNickname();
        _viewModel.Nickname = WellFormedNickname;
        await _viewModel.GoForward();
        _viewModel.Email = WellFormedEmail;
        await _viewModel.GoForward();
    }

    private async Task AnswerUpToNickname()
    {
        AnswerBirthDate(OldEnoughBirthYear);
        await _viewModel.GoForward();
    }

    private void AnswerBirthDate(int birthYear)
    {
        _viewModel.BirthDayOfMonthText = ToText(AnyBirthDayOfMonth);
        _viewModel.BirthMonthText = ToText(AnyBirthMonth);
        _viewModel.BirthYearText = ToText(birthYear);
    }

    private static string ToText(int number)
    {
        return number.ToString(CultureInfo.InvariantCulture);
    }

    private void ChangeNickname(string nickname)
    {
        _viewModel.ChangeAnswer(RegistrationStep.Nickname);
        _viewModel.Nickname = nickname;
    }

    private async Task ReachReviewWithNicknameInUse()
    {
        await AnswerAllQuestions();
        var rejection = new RegistrationRejection
        {
            Problem = RegistrationProblem.NicknameInUse,
            RejectedFields = _noRejectedFields,
            NicknameSuggestions = _suggestedNicknames,
            CurrentTermsVersion = CurrentTermsVersion,
        };
        RejectRegistration(rejection);
    }

    private async Task AnswerAllQuestions()
    {
        await AnswerUpToTerms();
        _viewModel.HasAcceptedTerms = true;
        await _viewModel.GoForward();
    }

    private async Task AnswerUpToTerms()
    {
        await AnswerUpToPassword();
        _viewModel.Password = StrongPassword;
        _viewModel.PasswordConfirmation = StrongPassword;
        await _viewModel.GoForward();
    }

    private void RejectRegistration(RegistrationRejection rejection)
    {
        var cause = new InvalidOperationException();
        _registrations.RegistrationFailure = new RegistrationRejectedException(rejection, cause);
    }

    private static RegistrationRejection CreateOutdatedTermsRejection()
    {
        return new RegistrationRejection
        {
            Problem = RegistrationProblem.OutdatedTerms,
            RejectedFields = _noRejectedFields,
            NicknameSuggestions = _noSuggestions,
            CurrentTermsVersion = NewerTermsVersion,
        };
    }

    private async Task OpenEmailInUseDialog()
    {
        await AnswerAllQuestions();
        var rejection = new RegistrationRejection
        {
            Problem = RegistrationProblem.EmailInUse,
            RejectedFields = _noRejectedFields,
            NicknameSuggestions = _noSuggestions,
            CurrentTermsVersion = CurrentTermsVersion,
        };
        RejectRegistration(rejection);
        await _viewModel.CreateAccount();
    }

    private async Task ReachReviewWithServerUnreachable()
    {
        await AnswerAllQuestions();
        _registrations.RegistrationFailure = new ServerUnreachableException();
    }

    private static RegistrationRejection CreateRejection(RegistrationProblem problem)
    {
        return new RegistrationRejection
        {
            Problem = problem,
            RejectedFields = _noRejectedFields,
            NicknameSuggestions = _noSuggestions,
            CurrentTermsVersion = CurrentTermsVersion,
        };
    }

    private static NicknameCheck CreateCheck(NicknameAvailability availability, string[] suggestions)
    {
        return new NicknameCheck
        {
            Availability = availability,
            Suggestions = suggestions,
        };
    }
}
