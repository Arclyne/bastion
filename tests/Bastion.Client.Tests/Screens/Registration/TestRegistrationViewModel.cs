using System;
using System.Globalization;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Registrations;
using Bastion.Client.Screens;
using Bastion.Client.Screens.Registration;
using Bastion.Client.Tests.Fakes;
using Bastion.Domain.Accounts;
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
    private const RegistrationProblem ProblemMissingFromEnum = (RegistrationProblem)99;
    private const int NoRegistrations = 0;
    private const int OneLoginShown = 1;
    private const int TwoRegistrations = 2;
    private const AnswerField FieldMissingFromEnum = (AnswerField)99;
    private const RegistrationStep StepBeforeFirstQuestion = (RegistrationStep)(-1);

    private static readonly DateTimeOffset _now = new(2026, 11, 23, 18, 0, 0, TimeSpan.Zero);
    private static readonly AnswerField[] _noRejectedFields = [];
    private static readonly string[] _noSuggestions = [];
    private static readonly string[] _suggestedNicknames = [SuggestedNickname];

    private readonly FakeRegistrationClient _registrations = new();
    private readonly FakeNavigator _navigator = new();
    private readonly FakeLanguageService _languages = new();
    private readonly ManualTimeProvider _timeProvider = new(_now);
    private readonly RegistrationViewModel _viewModel;

    public TestRegistrationViewModel()
    {
        _viewModel = new RegistrationViewModel(_languages, _registrations, _timeProvider, _navigator);
    }

    [Fact]
    public void Constructor_NewQuestionnaire_StartsOnBirthDate()
    {
        var viewModel = new RegistrationViewModel(_languages, _registrations, _timeProvider, _navigator);

        Assert.Equal(RegistrationStep.BirthDate, viewModel.CurrentStep);
    }

    [Fact]
    public void GoForward_SevenYearOld_OpensUnderAgeDialog()
    {
        AnswerBirthDate(SevenYearOldBirthYear);

        _viewModel.GoForward();

        Assert.True(_viewModel.IsUnderAgeDialogOpen);
    }

    [Fact]
    public void GoForward_SevenYearOld_ForgetsBirthYear()
    {
        AnswerBirthDate(SevenYearOldBirthYear);

        _viewModel.GoForward();

        Assert.Equal(string.Empty, _viewModel.BirthYearText);
    }

    [Fact]
    public void ShowLoginAfterUnderAge_SevenYearOld_ShowsLogin()
    {
        AnswerBirthDate(SevenYearOldBirthYear);
        _viewModel.GoForward();

        _viewModel.ShowLoginAfterUnderAge();

        Assert.Equal(OneLoginShown, _navigator.LoginShownCount);
    }

    [Fact]
    public void GoForward_BirthYearPastAgeLimit_MarksAnswerError()
    {
        AnswerBirthDate(PastAgeLimitBirthYear);

        _viewModel.GoForward();

        Assert.True(_viewModel.HasAnswerError);
    }

    [Theory]
    [InlineData(2027)]
    [InlineData(9995)]
    [InlineData(10000)]
    public void GoForward_BirthYearAfterThisYear_MarksAnswerError(int birthYear)
    {
        AnswerBirthDate(birthYear);

        _viewModel.GoForward();

        Assert.True(_viewModel.HasAnswerError);
    }

    [Fact]
    public void GoForward_MalformedNickname_StaysOnNickname()
    {
        AnswerUpToNickname();
        _viewModel.Nickname = MalformedNickname;

        _viewModel.GoForward();

        Assert.Equal(RegistrationStep.Nickname, _viewModel.CurrentStep);
    }

    [Fact]
    public void GoForward_MalformedNickname_MarksAnswerError()
    {
        AnswerUpToNickname();
        _viewModel.Nickname = MalformedNickname;

        _viewModel.GoForward();

        Assert.True(_viewModel.HasAnswerError);
    }

    [Fact]
    public void GoForward_PasswordWithNickname_ClearsPassword()
    {
        AnswerPasswordWithNickname();

        _viewModel.GoForward();

        Assert.Equal(string.Empty, _viewModel.Password);
    }

    [Fact]
    public void GoForward_PasswordWithNickname_ClearsPasswordConfirmation()
    {
        AnswerPasswordWithNickname();

        _viewModel.GoForward();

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
    public void GoForward_AllAnswered_ReachesReview()
    {
        AnswerUpToTerms();
        _viewModel.HasAcceptedTerms = true;

        _viewModel.GoForward();

        Assert.Equal(RegistrationStep.Review, _viewModel.CurrentStep);
    }

    [Fact]
    public void GoForward_ChangedNicknameInsidePassword_AsksPasswordAgain()
    {
        AnswerAllQuestions();
        ChangeNickname(NicknameInsidePassword);

        _viewModel.GoForward();

        Assert.Equal(RegistrationStep.Password, _viewModel.CurrentStep);
    }

    [Fact]
    public void GoForward_MalformedNicknameLeftBehind_ReturnsToNickname()
    {
        AnswerAllQuestions();
        ChangeNickname(MalformedNickname);
        _viewModel.GoBack();

        _viewModel.GoForward();

        Assert.Equal(RegistrationStep.Nickname, _viewModel.CurrentStep);
    }

    [Fact]
    public void GoForward_ChangedEmail_ReturnsToReview()
    {
        AnswerAllQuestions();
        _viewModel.ChangeAnswer(RegistrationStep.Email);
        _viewModel.Email = OtherEmail;

        _viewModel.GoForward();

        Assert.Equal(RegistrationStep.Review, _viewModel.CurrentStep);
    }

    [Fact]
    public void ChangeAnswer_Review_ThrowsArgumentOutOfRangeException()
    {
        AnswerAllQuestions();

        Action changeAnswer = () => _viewModel.ChangeAnswer(RegistrationStep.Review);

        Assert.Throws<ArgumentOutOfRangeException>(changeAnswer);
    }

    [Fact]
    public void ChangeAnswer_StepBeforeFirstQuestion_ThrowsArgumentOutOfRangeException()
    {
        AnswerAllQuestions();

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
    public void GoForward_AllAnswered_CaptionShowsReview()
    {
        AnswerUpToTerms();
        _viewModel.HasAcceptedTerms = true;

        _viewModel.GoForward();

        Assert.Equal(Strings.RegistrationReviewCaption, _viewModel.StepCaption);
    }

    [Fact]
    public void GoForward_AllAnswered_ShowsReviewedBirthDate()
    {
        var birthDate = new DateOnly(OldEnoughBirthYear, AnyBirthMonth, AnyBirthDayOfMonth);
        string expectedBirthDate = birthDate.ToString(ShortDatePattern, CultureInfo.CurrentCulture);
        AnswerUpToTerms();
        _viewModel.HasAcceptedTerms = true;

        _viewModel.GoForward();

        Assert.Equal(expectedBirthDate, _viewModel.ReviewedBirthDate);
    }

    [Fact]
    public void GoForward_AllAnswered_LeavesQuestions()
    {
        AnswerUpToTerms();
        _viewModel.HasAcceptedTerms = true;

        _viewModel.GoForward();

        Assert.False(_viewModel.IsQuestionStep);
    }

    [Fact]
    public void GoForward_MalformedNickname_ShowsInvalidAnswer()
    {
        AnswerUpToNickname();
        _viewModel.Nickname = MalformedNickname;

        _viewModel.GoForward();

        Assert.True(_viewModel.IsInvalidAnswerShown);
    }

    [Fact]
    public async Task CreateAccount_NicknameInUse_HidesInvalidAnswer()
    {
        ReachReviewWithNicknameInUse();

        await _viewModel.CreateAccount();

        Assert.False(_viewModel.IsInvalidAnswerShown);
    }

    [Fact]
    public async Task GoForward_MalformedNicknameAfterNicknameInUse_ShowsInvalidAnswer()
    {
        ReachReviewWithNicknameInUse();
        await _viewModel.CreateAccount();
        _viewModel.Nickname = MalformedNickname;

        _viewModel.GoForward();

        Assert.True(_viewModel.IsInvalidAnswerShown);
    }

    [Fact]
    public async Task CreateAccount_SpanishChosenAtLogin_SendsAccountLanguageCodes()
    {
        _languages.ChangeLanguage(LanguageCatalog.FindByCultureName(SpanishCultureName).GetValue());
        AnswerAllQuestions();
        (string, string) expectedLanguages = (AccountPolicy.SpanishLanguageCode, AccountPolicy.SpanishLanguageCode);

        await _viewModel.CreateAccount();

        AccountRegistration? registration = _registrations.LastRegistration;
        Assert.Equal(expectedLanguages, (registration?.PreferredLanguage, registration?.TermsLanguage));
    }

    [Fact]
    public async Task CreateAccount_OutdatedTerms_StaysOnReview()
    {
        AnswerAllQuestions();
        RejectRegistration(CreateOutdatedTermsRejection());

        await _viewModel.CreateAccount();

        Assert.Equal(RegistrationStep.Review, _viewModel.CurrentStep);
    }

    [Fact]
    public async Task CreateAccount_OutdatedTerms_ShowsServerTermsVersion()
    {
        AnswerAllQuestions();
        RejectRegistration(CreateOutdatedTermsRejection());
        string expectedMessage = string.Format(
            CultureInfo.CurrentCulture,
            Strings.RegistrationTermsOutdated,
            NewerTermsVersion);

        await _viewModel.CreateAccount();

        Assert.Equal(expectedMessage, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task CreateAccount_CodeNotSent_ShowsVerificationAsNotSent()
    {
        AnswerAllQuestions();
        _registrations.RegistrationDelivery = VerificationCodeDelivery.NotSent;

        await _viewModel.CreateAccount();

        Assert.Equal(VerificationCodeDelivery.NotSent, _navigator.LastPendingAccount?.VerificationCodeDelivery);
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
        ReachReviewWithServerUnreachable();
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
        AnswerAllQuestions();
        _registrations.RegistrationFailure = new ServerErrorException();
        (bool, bool) expectedDialog = (true, false);

        await _viewModel.CreateAccount();

        Assert.Equal(expectedDialog, (_viewModel.IsServerFailureDialogOpen, _viewModel.CanRetry));
    }

    [Fact]
    public async Task CreateAccount_NicknameNotAllowed_ClearsNickname()
    {
        AnswerAllQuestions();
        RejectRegistration(CreateRejection(RegistrationProblem.NicknameNotAllowed));
        (RegistrationStep, string) expectedAnswer = (RegistrationStep.Nickname, string.Empty);

        await _viewModel.CreateAccount();

        Assert.Equal(expectedAnswer, (_viewModel.CurrentStep, _viewModel.Nickname));
    }

    [Fact]
    public async Task CreateAccount_NicknameNotAllowed_ShowsNicknameNotAllowed()
    {
        AnswerAllQuestions();
        RejectRegistration(CreateRejection(RegistrationProblem.NicknameNotAllowed));
        (NoticeTone, string) expectedNotice = (NoticeTone.Warning, Strings.RegistrationNicknameNotAllowed);

        await _viewModel.CreateAccount();

        Assert.Equal(expectedNotice, (_viewModel.NoticeTone, _viewModel.NoticeMessage));
    }

    [Fact]
    public async Task CreateAccount_NicknameInUse_ShowsNicknameInUse()
    {
        ReachReviewWithNicknameInUse();
        (NoticeTone, string) expectedNotice = (NoticeTone.Warning, Strings.RegistrationNicknameInUse);

        await _viewModel.CreateAccount();

        Assert.Equal(expectedNotice, (_viewModel.NoticeTone, _viewModel.NoticeMessage));
    }

    [Fact]
    public async Task CreateAccount_ProblemMissingFromEnum_ThrowsArgumentOutOfRangeException()
    {
        AnswerAllQuestions();
        RejectRegistration(CreateRejection(ProblemMissingFromEnum));
        Func<Task> createAccount = _viewModel.CreateAccount;

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(createAccount);
    }

    [Fact]
    public void GoForward_MismatchedConfirmation_ShowsPasswordMismatch()
    {
        AnswerUpToPassword();
        _viewModel.Password = StrongPassword;
        _viewModel.PasswordConfirmation = StrongPassword + StrongPassword;
        (NoticeTone, string) expectedNotice = (NoticeTone.Warning, Strings.RegistrationPasswordMismatch);

        _viewModel.GoForward();

        Assert.Equal(expectedNotice, (_viewModel.NoticeTone, _viewModel.NoticeMessage));
    }

    [Fact]
    public void GoForward_WeakPassword_ShowsPasswordWeak()
    {
        AnswerUpToPassword();
        _viewModel.Password = WeakPassword;
        _viewModel.PasswordConfirmation = WeakPassword;
        (NoticeTone, string) expectedNotice = (NoticeTone.Warning, Strings.RegistrationPasswordWeak);

        _viewModel.GoForward();

        Assert.Equal(expectedNotice, (_viewModel.NoticeTone, _viewModel.NoticeMessage));
    }

    [Theory]
    [InlineData("1", "12", "2026")]
    [InlineData("30", "2", "2010")]
    [InlineData("31", "4", "2010")]
    [InlineData("0", "6", "2010")]
    [InlineData("15", "13", "2010")]
    [InlineData("", "6", "2010")]
    public void GoForward_ImpossibleOrFutureBirthDate_MarksAnswerError(string dayOfMonth, string month, string year)
    {
        _viewModel.GoForward();
        _viewModel.BirthDayOfMonthText = dayOfMonth;
        _viewModel.BirthMonthText = month;
        _viewModel.BirthYearText = year;

        _viewModel.GoForward();

        Assert.True(_viewModel.HasAnswerError);
    }

    [Fact]
    public void GoForward_SevenYearOldFromReview_ForgetsNicknameAndEmail()
    {
        AnswerAllQuestions();
        _viewModel.ChangeAnswer(RegistrationStep.BirthDate);
        _viewModel.BirthYearText = ToText(SevenYearOldBirthYear);
        (string, string) expectedAnswers = (string.Empty, string.Empty);

        _viewModel.GoForward();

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
        AnswerAllQuestions();
        RejectRegistration(CreateOutdatedTermsRejection());

        await _viewModel.CreateAccount();

        Assert.False(_viewModel.CanCreateAccount);
    }

    [Fact]
    public async Task CreateAccount_AfterOutdatedTerms_DoesNotSendAgain()
    {
        AnswerAllQuestions();
        RejectRegistration(CreateOutdatedTermsRejection());
        await _viewModel.CreateAccount();

        await _viewModel.CreateAccount();

        Assert.Equal(OneRegistration, _registrations.RegisterCount);
    }

    [Fact]
    public async Task AskToDiscardRegistration_WhileCreatingAccount_KeepsDiscardDialogClosed()
    {
        AnswerAllQuestions();
        _registrations.HoldsRegistration = true;
        Task accountCreation = _viewModel.CreateAccount();
        await _registrations.RegistrationStarted.Task;

        _viewModel.AskToDiscardRegistration();
        _registrations.RegistrationRelease.SetResult();
        await accountCreation;

        Assert.False(_viewModel.IsDiscardDialogOpen);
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
    public void CloseOpenDialog_UnderAgeDialogOpen_ShowsLogin()
    {
        AnswerBirthDate(SevenYearOldBirthYear);
        _viewModel.GoForward();

        _viewModel.CloseOpenDialog();

        Assert.Equal(OneLoginShown, _navigator.LoginShownCount);
    }

    [Fact]
    public async Task CreateAccount_FromReview_ShowsVerificationForEmail()
    {
        AnswerAllQuestions();

        await _viewModel.CreateAccount();

        Assert.Equal(WellFormedEmail, _navigator.LastPendingAccount?.Identifier);
    }

    [Theory]
    [InlineData("rival@example.com")]
    [InlineData("a.villalobos@correo-universitario.uv.mx")]
    public async Task CreateAccount_EnglishOrSpanishEmail_SendsSameEmail(string email)
    {
        AnswerAllQuestions();
        _viewModel.ChangeAnswer(RegistrationStep.Email);
        _viewModel.Email = email;
        _viewModel.GoForward();

        await _viewModel.CreateAccount();

        Assert.Equal(email, _registrations.LastRegistration?.Email);
    }

    [Fact]
    public async Task CreateAccount_PaddedNickname_SendsTrimmedNickname()
    {
        AnswerAllQuestions();
        ChangeNickname(PaddedNickname);
        _viewModel.GoForward();

        await _viewModel.CreateAccount();

        Assert.Equal(WellFormedNickname, _registrations.LastRegistration?.Nickname);
    }

    [Theory]
    [InlineData("rival_one")]
    [InlineData("peón_ñandú")]
    public async Task CreateAccount_EnglishOrSpanishNickname_SendsSameNickname(string nickname)
    {
        AnswerAllQuestions();
        ChangeNickname(nickname);
        _viewModel.GoForward();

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
        ReachReviewWithNicknameInUse();

        await _viewModel.CreateAccount();

        Assert.Equal(RegistrationStep.Nickname, _viewModel.CurrentStep);
    }

    [Fact]
    public async Task CreateAccount_NicknameInUse_OffersNicknameSuggestions()
    {
        ReachReviewWithNicknameInUse();

        await _viewModel.CreateAccount();

        Assert.Equal(_suggestedNicknames, _viewModel.NicknameSuggestions);
    }

    [Fact]
    public async Task GoForward_SuggestionAfterNicknameInUse_ReturnsToReview()
    {
        ReachReviewWithNicknameInUse();
        await _viewModel.CreateAccount();
        _viewModel.PickNicknameSuggestion(SuggestedNickname);

        _viewModel.GoForward();

        Assert.Equal(RegistrationStep.Review, _viewModel.CurrentStep);
    }

    [Fact]
    public async Task CreateAccount_InvalidBirthDateAndEmail_ReturnsToBirthDate()
    {
        AnswerAllQuestions();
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
        AnswerAllQuestions();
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
        AnswerAllQuestions();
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
        AnswerAllQuestions();
        _registrations.RegistrationFailure = new ConnectionLostException();

        await _viewModel.CreateAccount();

        Assert.True(_viewModel.IsOutcomeUnknownDialogOpen);
    }

    [Fact]
    public async Task CreateAccount_ServerError_ReturnsToPassword()
    {
        AnswerAllQuestions();
        _registrations.RegistrationFailure = new ServerErrorException();

        await _viewModel.CreateAccount();

        Assert.Equal(RegistrationStep.Password, _viewModel.CurrentStep);
    }

    [Fact]
    public async Task CreateAccount_ServerError_ClearsPassword()
    {
        AnswerAllQuestions();
        _registrations.RegistrationFailure = new ServerErrorException();

        await _viewModel.CreateAccount();

        Assert.Equal(string.Empty, _viewModel.Password);
    }

    [Fact]
    public async Task CreateAccount_ServerUnreachable_OffersRetry()
    {
        ReachReviewWithServerUnreachable();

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
    public void StepNumber_AllAnswered_GoesPastLastQuestion()
    {
        AnswerAllQuestions();

        int stepNumber = _viewModel.StepNumber;

        Assert.Equal(ReviewStepNumber, stepNumber);
    }

    [Fact]
    public void GoBack_OnNickname_ReturnsToBirthDate()
    {
        AnswerUpToNickname();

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

        Assert.Equal(OneLoginShown, _navigator.LoginShownCount);
    }

    [Fact]
    public async Task LogInInstead_EmailInUse_ShowsLogin()
    {
        await OpenEmailInUseDialog();

        _viewModel.LogInInstead();

        Assert.Equal(OneLoginShown, _navigator.LoginShownCount);
    }

    [Fact]
    public async Task CloseEmailInUseDialog_EmailInUse_ClosesEmailInUseDialog()
    {
        await OpenEmailInUseDialog();

        _viewModel.CloseEmailInUseDialog();

        Assert.False(_viewModel.IsEmailInUseDialogOpen);
    }

    [Fact]
    public async Task ShowLoginAfterUnknownOutcome_ConnectionLost_ShowsLogin()
    {
        AnswerAllQuestions();
        _registrations.RegistrationFailure = new ConnectionLostException();
        await _viewModel.CreateAccount();

        _viewModel.ShowLoginAfterUnknownOutcome();

        Assert.Equal(OneLoginShown, _navigator.LoginShownCount);
    }

    [Fact]
    public async Task RetryCreateAccount_ServerUnreachable_SendsAgain()
    {
        ReachReviewWithServerUnreachable();
        await _viewModel.CreateAccount();

        await _viewModel.RetryCreateAccount();

        Assert.Equal(TwoRegistrations, _registrations.RegisterCount);
    }

    [Fact]
    public async Task CloseServerFailureDialog_ServerUnreachable_ClosesServerFailureDialog()
    {
        ReachReviewWithServerUnreachable();
        await _viewModel.CreateAccount();

        _viewModel.CloseServerFailureDialog();

        Assert.False(_viewModel.IsServerFailureDialogOpen);
    }

    private void AnswerPasswordWithNickname()
    {
        AnswerUpToPassword();
        _viewModel.Password = PasswordWithNickname;
        _viewModel.PasswordConfirmation = PasswordWithNickname;
    }

    private void AnswerUpToPassword()
    {
        AnswerUpToNickname();
        _viewModel.Nickname = WellFormedNickname;
        _viewModel.GoForward();
        _viewModel.Email = WellFormedEmail;
        _viewModel.GoForward();
    }

    private void AnswerUpToNickname()
    {
        AnswerBirthDate(OldEnoughBirthYear);
        _viewModel.GoForward();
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

    private void ReachReviewWithNicknameInUse()
    {
        AnswerAllQuestions();
        var rejection = new RegistrationRejection
        {
            Problem = RegistrationProblem.NicknameInUse,
            RejectedFields = _noRejectedFields,
            NicknameSuggestions = _suggestedNicknames,
            CurrentTermsVersion = CurrentTermsVersion,
        };
        RejectRegistration(rejection);
    }

    private void AnswerAllQuestions()
    {
        AnswerUpToTerms();
        _viewModel.HasAcceptedTerms = true;
        _viewModel.GoForward();
    }

    private void AnswerUpToTerms()
    {
        AnswerUpToPassword();
        _viewModel.Password = StrongPassword;
        _viewModel.PasswordConfirmation = StrongPassword;
        _viewModel.GoForward();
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
        AnswerAllQuestions();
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

    private void ReachReviewWithServerUnreachable()
    {
        AnswerAllQuestions();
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
}
