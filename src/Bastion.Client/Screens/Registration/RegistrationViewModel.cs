using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts.Login;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Registrations;
using Bastion.Domain.Accounts;
using Gum.Mvvm;
using log4net;

namespace Bastion.Client.Screens.Registration;

public sealed class RegistrationViewModel : ViewModel
{
    public const int QuestionCount = LastQuestionIndex + 1;

    private const RegistrationStep FirstQuestion = RegistrationStep.BirthDate;
    private const RegistrationStep LastQuestion = RegistrationStep.Terms;
    private const int LastQuestionIndex = (int)LastQuestion;
    private const RegistrationStep NoQuestion = (RegistrationStep)(-1);
    private const int UnansweredDatePart = 0;
    private const int FirstCalendarYear = 1;
    private const int FirstMonth = 1;
    private const int LastMonth = 12;
    private const int FirstDayOfMonth = 1;
    private const int DayOfMonthDigitCount = 2;
    private const int MonthDigitCount = 2;
    private const int YearDigitCount = 4;
    private const string ShortDatePattern = "d";

    private const PasswordShortfalls PersonalDataShortfalls =
        PasswordShortfalls.ContainsNickname | PasswordShortfalls.ContainsEmail;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(RegistrationViewModel));

    private static readonly IReadOnlyDictionary<AnswerField, RegistrationStep> _questionsByField =
        new Dictionary<AnswerField, RegistrationStep>
        {
            [AnswerField.PreferredLanguage] = RegistrationStep.Terms,
            [AnswerField.BirthDate] = RegistrationStep.BirthDate,
            [AnswerField.Nickname] = RegistrationStep.Nickname,
            [AnswerField.Email] = RegistrationStep.Email,
            [AnswerField.Password] = RegistrationStep.Password,
            [AnswerField.TermsLanguage] = RegistrationStep.Terms,
        };

    private readonly ILanguageService _languages;
    private readonly IRegistrationClient _registrations;
    private readonly TimeProvider _timeProvider;
    private readonly INavigator _navigator;
    private readonly IReadOnlyDictionary<RegistrationStep, Func<bool>> _answerChecksByQuestion;
    private bool _isChangingFromReview;

    public RegistrationViewModel(
        ILanguageService languages,
        IRegistrationClient registrations,
        TimeProvider timeProvider,
        INavigator navigator)
    {
        ArgumentNullException.ThrowIfNull(languages);
        ArgumentNullException.ThrowIfNull(registrations);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(navigator);

        _languages = languages;
        _registrations = registrations;
        _timeProvider = timeProvider;
        _navigator = navigator;
        _answerChecksByQuestion = new Dictionary<RegistrationStep, Func<bool>>
        {
            [RegistrationStep.BirthDate] = IsBirthDateValid,
            [RegistrationStep.Nickname] = IsNicknameValid,
            [RegistrationStep.Email] = IsEmailValid,
            [RegistrationStep.Password] = IsPasswordAccepted,
            [RegistrationStep.Terms] = AreTermsAccepted,
        };
        CurrentStep = FirstQuestion;
        BirthDayOfMonthText = string.Empty;
        BirthMonthText = string.Empty;
        BirthYearText = string.Empty;
        Nickname = string.Empty;
        Email = string.Empty;
        Password = string.Empty;
        PasswordConfirmation = string.Empty;
        NicknameSuggestions = [];
        ReviewedBirthDate = string.Empty;
        NoticeTitle = string.Empty;
        NoticeMessage = string.Empty;
        DialogTitleKey = string.Empty;
        DialogMessageKey = string.Empty;
    }

    public string AccountLanguageNote =>
        string.Format(
            CultureInfo.CurrentCulture,
            Strings.RegistrationReviewLanguageNote,
            _languages.CurrentLanguage.DisplayName);

    public RegistrationStep CurrentStep
    {
        get => Get<RegistrationStep>();
        private set
        {
            Set(value);
            ShowStepCaption();
        }
    }

    [DependsOn(nameof(CurrentStep))]
    public int StepNumber
    {
        get
        {
            int stepIndex = (int)CurrentStep;
            int stepNumber = stepIndex + 1;
            return stepNumber;
        }
    }

    public string StepCaption
    {
        get => Get<string>();
        private set => Set(value);
    }

    [DependsOn(nameof(CurrentStep))]
    public bool IsBirthDateStep => CurrentStep == RegistrationStep.BirthDate;

    [DependsOn(nameof(CurrentStep))]
    public bool IsNicknameStep => CurrentStep == RegistrationStep.Nickname;

    [DependsOn(nameof(CurrentStep))]
    public bool IsEmailStep => CurrentStep == RegistrationStep.Email;

    [DependsOn(nameof(CurrentStep))]
    public bool IsPasswordStep => CurrentStep == RegistrationStep.Password;

    [DependsOn(nameof(CurrentStep))]
    public bool IsTermsStep => CurrentStep == RegistrationStep.Terms;

    [DependsOn(nameof(CurrentStep))]
    public bool IsReviewStep => CurrentStep == RegistrationStep.Review;

    [DependsOn(nameof(CurrentStep))]
    public bool IsQuestionStep => CurrentStep != RegistrationStep.Review;

    [DependsOn(nameof(CurrentStep))]
    public bool CanGoBack => CurrentStep != FirstQuestion;

    public string BirthDayOfMonthText
    {
        get => Get<string>();
        set => SetAnswer(KeepDigits(value, DayOfMonthDigitCount), nameof(BirthDayOfMonthText));
    }

    public string BirthMonthText
    {
        get => Get<string>();
        set => SetAnswer(KeepDigits(value, MonthDigitCount), nameof(BirthMonthText));
    }

    public string BirthYearText
    {
        get => Get<string>();
        set => SetAnswer(KeepDigits(value, YearDigitCount), nameof(BirthYearText));
    }

    public string Nickname
    {
        get => Get<string>();
        set
        {
            if (value == Nickname)
            {
                return;
            }

            SetAnswer(value, nameof(Nickname));
            NicknameSuggestions = [];
        }
    }

    public IReadOnlyList<string> NicknameSuggestions
    {
        get => Get<IReadOnlyList<string>>();
        private set => Set(value);
    }

    [DependsOn(nameof(NicknameSuggestions))]
    public bool HasNicknameSuggestions => NicknameSuggestions.Count > 0;

    public string Email
    {
        get => Get<string>();
        set => SetAnswer(value, nameof(Email));
    }

    public string Password
    {
        get => Get<string>();
        set => SetAnswer(value, nameof(Password));
    }

    public string PasswordConfirmation
    {
        get => Get<string>();
        set => SetAnswer(value, nameof(PasswordConfirmation));
    }

    [DependsOn(nameof(Password))]
    public bool IsPasswordLongEnough => IsPasswordFreeOf(PasswordShortfalls.TooShort);

    [DependsOn(nameof(Password))]
    public bool IsPasswordVariedEnough => IsPasswordFreeOf(PasswordShortfalls.TooFewCharacterGroups);

    [DependsOn(nameof(Password))]
    [DependsOn(nameof(Nickname))]
    [DependsOn(nameof(Email))]
    public bool IsPasswordFreeOfPersonalData => IsPasswordFreeOf(PersonalDataShortfalls);

    public bool HasAcceptedTerms
    {
        get => Get<bool>();
        set => SetAnswer(value, nameof(HasAcceptedTerms));
    }

    public string ReviewedBirthDate
    {
        get => Get<string>();
        private set => Set(value);
    }

    public bool HasAnswerError
    {
        get => Get<bool>();
        private set => Set(value);
    }

    [DependsOn(nameof(HasAnswerError))]
    [DependsOn(nameof(NoticeTone))]
    public bool IsInvalidAnswerShown => HasAnswerError && !HasNotice;

    private bool IsBusy
    {
        get => Get<bool>();
        set => Set(value);
    }

    [DependsOn(nameof(IsBusy))]
    public bool IsIdle => !IsBusy;

    private bool AreTermsOutdated
    {
        get => Get<bool>();
        set => Set(value);
    }

    [DependsOn(nameof(IsBusy))]
    [DependsOn(nameof(AreTermsOutdated))]
    public bool CanCreateAccount => !IsBusy && !AreTermsOutdated;

    [DependsOn(nameof(IsBusy))]
    public string CreateButtonTextKey => IsBusy
        ? nameof(Strings.RegistrationCreateButtonBusy)
        : nameof(Strings.RegistrationCreateButton);

    public NoticeTone NoticeTone
    {
        get => Get<NoticeTone>();
        private set => Set(value);
    }

    [DependsOn(nameof(NoticeTone))]
    public bool HasNotice => NoticeTone != NoticeTone.None;

    public string NoticeTitle
    {
        get => Get<string>();
        private set => Set(value);
    }

    public string NoticeMessage
    {
        get => Get<string>();
        private set => Set(value);
    }

    public bool IsDiscardDialogOpen
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool IsUnderAgeDialogOpen
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool IsEmailInUseDialogOpen
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool IsOutcomeUnknownDialogOpen
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool IsServerFailureDialogOpen
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public string DialogTitleKey
    {
        get => Get<string>();
        private set => Set(value);
    }

    public string DialogMessageKey
    {
        get => Get<string>();
        private set => Set(value);
    }

    public bool CanRetry
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public async Task GoForward()
    {
        if (CurrentStep == RegistrationStep.Review || IsBusy)
        {
            return;
        }

        if (!IsAnswerValid(CurrentStep))
        {
            RejectAnswer();
            return;
        }

        if (CurrentStep == RegistrationStep.BirthDate && !IsOldEnough())
        {
            RejectUnderAge();
            return;
        }

        if (CurrentStep == RegistrationStep.Nickname && !await IsNicknameFree())
        {
            return;
        }

        ClearNotice();
        CurrentStep = FindNextStep();
        if (CurrentStep == RegistrationStep.Review)
        {
            StartReview();
        }
        else if (_isChangingFromReview)
        {
            ExplainAnswer();
        }
    }

    public void GoBack()
    {
        if (!CanGoBack)
        {
            return;
        }

        HasAnswerError = false;
        NicknameSuggestions = [];
        ClearNotice();
        CurrentStep -= 1;
    }

    public void ChangeAnswer(RegistrationStep question)
    {
        if (question is < FirstQuestion or > LastQuestion)
        {
            throw new ArgumentOutOfRangeException(nameof(question), question, "Only a question can be changed.");
        }

        if (CurrentStep != RegistrationStep.Review)
        {
            return;
        }

        ClearNotice();
        ReturnToQuestion(question);
    }

    public void PickNicknameSuggestion(string nickname)
    {
        ArgumentNullException.ThrowIfNull(nickname);

        Nickname = nickname;
    }

    public async Task CreateAccount()
    {
        if (!CanCreateAccount || CurrentStep != RegistrationStep.Review)
        {
            return;
        }

        ClearNotice();
        IsBusy = true;
        try
        {
            await SubmitAnswers();
        }
        finally
        {
            IsBusy = false;
        }
    }

    public Task RetryCreateAccount()
    {
        CloseServerFailureDialog();
        return CreateAccount();
    }

    public void CloseServerFailureDialog()
    {
        IsServerFailureDialogOpen = false;
    }

    public void AskToDiscardRegistration()
    {
        if (IsBusy)
        {
            return;
        }

        IsDiscardDialogOpen = true;
    }

    public void KeepEditing()
    {
        IsDiscardDialogOpen = false;
    }

    public void DiscardRegistration()
    {
        IsDiscardDialogOpen = false;
        _navigator.ShowLogin();
    }

    public void ShowLoginAfterUnderAge()
    {
        IsUnderAgeDialogOpen = false;
        _navigator.ShowLogin();
    }

    public void LogInInstead()
    {
        IsEmailInUseDialogOpen = false;
        ReturnToLoginWithEmail();
    }

    public void CloseEmailInUseDialog()
    {
        IsEmailInUseDialogOpen = false;
    }

    public void ShowLoginAfterUnknownOutcome()
    {
        IsOutcomeUnknownDialogOpen = false;
        ReturnToLoginWithEmail();
    }

    private void ReturnToLoginWithEmail()
    {
        string email = Email.Trim();
        _navigator.ReturnToLogin(email);
    }

    public bool HasOpenDialog()
    {
        bool hasOpenDialog = IsDiscardDialogOpen
            || IsEmailInUseDialogOpen
            || IsServerFailureDialogOpen
            || IsUnderAgeDialogOpen
            || IsOutcomeUnknownDialogOpen;
        return hasOpenDialog;
    }

    public bool CloseOpenDialog()
    {
        if (IsDiscardDialogOpen)
        {
            KeepEditing();
            return true;
        }

        if (IsEmailInUseDialogOpen)
        {
            CloseEmailInUseDialog();
            return true;
        }

        if (IsServerFailureDialogOpen)
        {
            CloseServerFailureDialog();
            return true;
        }

        if (IsUnderAgeDialogOpen)
        {
            ShowLoginAfterUnderAge();
            return true;
        }

        if (IsOutcomeUnknownDialogOpen)
        {
            ShowLoginAfterUnknownOutcome();
            return true;
        }

        return false;
    }

    private void ShowStepCaption()
    {
        string stepCaption = Strings.RegistrationReviewCaption;
        if (CurrentStep != RegistrationStep.Review)
        {
            stepCaption = string.Format(
                CultureInfo.CurrentCulture,
                Strings.RegistrationStepFormat,
                StepNumber,
                QuestionCount);
        }

        StepCaption = stepCaption;
    }

    private bool IsBirthDateValid()
    {
        DateOnly today = GetLocalToday();
        int birthDayOfMonth = ReadDatePart(BirthDayOfMonthText);
        int birthMonth = ReadDatePart(BirthMonthText);
        int birthYear = ReadDatePart(BirthYearText);
        bool isMonthInRange = IsInRange(birthMonth, FirstMonth, LastMonth);
        bool isYearInRange = IsInRange(birthYear, FirstCalendarYear, today.Year);
        bool isBirthDateValid = isMonthInRange && isYearInRange;
        if (isBirthDateValid)
        {
            int daysInMonth = DateTime.DaysInMonth(birthYear, birthMonth);
            isBirthDateValid = IsInRange(birthDayOfMonth, FirstDayOfMonth, daysInMonth);
        }

        if (isBirthDateValid)
        {
            var birthDate = new DateOnly(birthYear, birthMonth, birthDayOfMonth);
            isBirthDateValid = birthDate <= today && AgePolicy.IsUnderAgeLimit(birthDate, today);
        }

        return isBirthDateValid;
    }

    private DateOnly GetLocalToday()
    {
        DateTimeOffset now = _timeProvider.GetLocalNow();
        var today = DateOnly.FromDateTime(now.DateTime);
        return today;
    }

    private static int ReadDatePart(string datePartText)
    {
        bool isNumber = int.TryParse(datePartText, NumberStyles.None, CultureInfo.InvariantCulture, out int datePart);
        if (!isNumber)
        {
            datePart = UnansweredDatePart;
        }

        return datePart;
    }

    private static bool IsInRange(int value, int first, int last)
    {
        return value >= first && value <= last;
    }

    private DateOnly ComposeBirthDate()
    {
        int birthDayOfMonth = ReadDatePart(BirthDayOfMonthText);
        int birthMonth = ReadDatePart(BirthMonthText);
        int birthYear = ReadDatePart(BirthYearText);
        return new DateOnly(birthYear, birthMonth, birthDayOfMonth);
    }

    private bool IsNicknameValid()
    {
        string nickname = Nickname.Trim();
        return AccountPolicy.IsValidNickname(nickname);
    }

    private async Task<bool> IsNicknameFree()
    {
        string nickname = Nickname.Trim();
        IsBusy = true;
        try
        {
            NicknameCheck check = await Task.Run(() => _registrations.CheckNickname(nickname));
            return AcceptCheckedNickname(check);
        }
        catch (ServerUnreachableException ex)
        {
            LogUncheckedNickname(ex);
        }
        catch (ConnectionLostException ex)
        {
            LogUncheckedNickname(ex);
        }
        catch (ServerErrorException ex)
        {
            LogUncheckedNickname(ex);
        }
        finally
        {
            IsBusy = false;
        }

        return true;
    }

    private static void LogUncheckedNickname(Exception cause)
    {
        _logger.Warn("The nickname could not be checked; the sign-up checks it again at the end.", cause);
    }

    private bool AcceptCheckedNickname(NicknameCheck check)
    {
        switch (check.Availability)
        {
            case NicknameAvailability.Available:
                NicknameSuggestions = [];
                return true;
            case NicknameAvailability.Invalid:
                RejectAnswer();
                return false;
            case NicknameAvailability.NotAllowed:
                Nickname = string.Empty;
                HasAnswerError = true;
                ShowWarning(Strings.RegistrationNicknameNotAllowed);
                return false;
            case NicknameAvailability.InUse:
                NicknameSuggestions = check.Suggestions;
                HasAnswerError = true;
                ShowWarning(Strings.RegistrationNicknameInUse);
                return false;
            default:
                throw new ArgumentOutOfRangeException(
                    nameof(check),
                    check.Availability,
                    "Unsupported nickname availability.");
        }
    }

    private bool IsEmailValid()
    {
        string email = Email.Trim();
        return AccountPolicy.IsValidEmail(email);
    }

    private bool IsPasswordAccepted()
    {
        bool isPasswordStrong = IsPasswordStrong();
        return isPasswordStrong && Password == PasswordConfirmation;
    }

    private bool IsPasswordStrong()
    {
        PasswordShortfalls shortfalls = FindPasswordShortfalls();
        return shortfalls == PasswordShortfalls.None;
    }

    private PasswordShortfalls FindPasswordShortfalls()
    {
        string nickname = Nickname.Trim();
        string email = Email.Trim();
        return PasswordPolicy.FindShortfalls(Password, nickname, email);
    }

    private bool AreTermsAccepted()
    {
        return HasAcceptedTerms;
    }

    private void ClearNotice()
    {
        ShowNotice(NoticeTone.None, string.Empty, string.Empty);
    }

    private void ShowNotice(NoticeTone tone, string title, string message)
    {
        NoticeTitle = title;
        NoticeMessage = message;
        NoticeTone = tone;
    }

    private static string KeepDigits(string? text, int maximumLength)
    {
        string digits = string.Empty;
        if (text is not null)
        {
            IEnumerable<char> keptDigits = text.Where(char.IsAsciiDigit).Take(maximumLength);
            char[] digitCharacters = [.. keptDigits];
            digits = new string(digitCharacters);
        }

        return digits;
    }

    private void SetAnswer<TAnswer>(TAnswer answer, string propertyName)
    {
        if (answer is null || !Set(answer, propertyName))
        {
            return;
        }

        HasAnswerError = false;
        ClearNotice();
    }

    private bool IsPasswordFreeOf(PasswordShortfalls unwantedShortfalls)
    {
        PasswordShortfalls shortfalls = FindPasswordShortfalls();
        PasswordShortfalls foundShortfalls = shortfalls & unwantedShortfalls;
        return foundShortfalls == PasswordShortfalls.None;
    }

    private void RejectAnswer()
    {
        string passwordProblem = DescribePasswordProblem();
        ClearNotice();
        if (CurrentStep == RegistrationStep.Password)
        {
            ClearPassword();
            ShowWarning(passwordProblem);
        }

        HasAnswerError = true;
    }

    private void ExplainAnswer()
    {
        HasAnswerError = true;
        if (CurrentStep == RegistrationStep.Password)
        {
            string passwordProblem = DescribePasswordProblem();
            ShowWarning(passwordProblem);
        }
    }

    private string DescribePasswordProblem()
    {
        bool isPasswordStrong = IsPasswordStrong();
        string problemMessage = isPasswordStrong
            ? Strings.RegistrationPasswordMismatch
            : Strings.RegistrationPasswordWeak;
        return problemMessage;
    }

    private void ShowWarning(string message)
    {
        ShowNotice(NoticeTone.Warning, string.Empty, message);
    }

    private void ClearPassword()
    {
        Password = string.Empty;
        PasswordConfirmation = string.Empty;
    }

    private bool IsOldEnough()
    {
        DateOnly today = GetLocalToday();
        DateOnly birthDate = ComposeBirthDate();
        return AgePolicy.IsOldEnough(birthDate, today);
    }

    private void ShowReviewedBirthDate()
    {
        DateOnly birthDate = ComposeBirthDate();
        ReviewedBirthDate = birthDate.ToString(ShortDatePattern, CultureInfo.CurrentCulture);
    }

    private void RejectUnderAge()
    {
        ForgetAnswers();
        IsUnderAgeDialogOpen = true;
    }

    private void ForgetAnswers()
    {
        BirthDayOfMonthText = string.Empty;
        BirthMonthText = string.Empty;
        BirthYearText = string.Empty;
        Nickname = string.Empty;
        Email = string.Empty;
        ClearPassword();
        HasAcceptedTerms = false;
    }

    private void StartReview()
    {
        _isChangingFromReview = false;
        ShowReviewedBirthDate();
        if (AreTermsOutdated)
        {
            ShowWarning(Strings.RegistrationTermsOutdated);
        }
    }

    private RegistrationStep FindNextStep()
    {
        if (_isChangingFromReview)
        {
            return FindFirstInvalidStep();
        }

        RegistrationStep nextStep = CurrentStep + 1;
        return nextStep;
    }

    private RegistrationStep FindFirstInvalidStep()
    {
        IEnumerable<RegistrationStep> invalidQuestions = _answerChecksByQuestion.Keys
            .Where(question => !IsAnswerValid(question));
        return FindEarliestStep(invalidQuestions);
    }

    private bool IsAnswerValid(RegistrationStep question)
    {
        Func<bool> checkAnswer = _answerChecksByQuestion.GetValueOrDefault(question)
            ?? throw new ArgumentOutOfRangeException(nameof(question), question, "Only a question has an answer to check.");

        return checkAnswer();
    }

    private static RegistrationStep FindEarliestStep(IEnumerable<RegistrationStep> steps)
    {
        RegistrationStep earliestStep = steps
            .DefaultIfEmpty(RegistrationStep.Review)
            .Min();
        return earliestStep;
    }

    private async Task SubmitAnswers()
    {
        try
        {
            AccountRegistration registration = CollectAnswers();
            VerificationCodeDelivery verificationCodeDelivery = await Task.Run(
                () => _registrations.Register(registration));
            var pendingAccount = new PendingAccount(registration.Email, verificationCodeDelivery);
            _navigator.ShowEmailVerification(pendingAccount);
        }
        catch (OutdatedClientException ex)
        {
            _logger.Warn($"The server no longer accepts this version. MinimumVersion={ex.MinimumVersion}", ex);
            ShowWarning(Strings.LoginClientOutdated);
        }
        catch (RegistrationRejectedException ex)
        {
            _logger.Warn($"The server turned down the registration. Problem={ex.Rejection.Problem}", ex);
            ReturnToRejectedAnswer(ex.Rejection);
        }
        catch (ServerUnreachableException ex)
        {
            _logger.Error("The server could not be reached.", ex);
            ShowServerFailureDialog(
                nameof(Strings.DialogServerUnreachableTitle),
                nameof(Strings.DialogServerUnreachableMessage),
                canRetry: true);
        }
        catch (ConnectionLostException ex)
        {
            _logger.Error("The connection was lost while the account was being created.", ex);
            IsOutcomeUnknownDialogOpen = true;
        }
        catch (ServerErrorException ex)
        {
            _logger.Error("The server could not complete the registration.", ex);
            ClearPassword();
            ReturnToQuestion(RegistrationStep.Password);
            ShowServerFailureDialog(
                nameof(Strings.RegistrationServerErrorTitle),
                nameof(Strings.RegistrationServerErrorMessage),
                canRetry: false);
        }
    }

    private AccountRegistration CollectAnswers()
    {
        string languageCode = _languages.CurrentLanguage.AccountLanguageCode;
        string nickname = Nickname.Trim();
        string email = Email.Trim();
        DateOnly birthDate = ComposeBirthDate();
        return new AccountRegistration
        {
            Nickname = nickname,
            Email = email,
            Password = Password,
            BirthDate = birthDate,
            PreferredLanguage = languageCode,
            TermsVersion = TermsOfUse.CurrentVersion,
            TermsLanguage = languageCode,
        };
    }

    private void ReturnToRejectedAnswer(RegistrationRejection rejection)
    {
        switch (rejection.Problem)
        {
            case RegistrationProblem.InvalidData:
                RegistrationStep firstRejectedStep = FindFirstRejectedStep(rejection.RejectedFields);
                RejectQuestion(firstRejectedStep);
                ShowWarning(Strings.RegistrationInvalidData);
                break;
            case RegistrationProblem.NicknameNotAllowed:
                Nickname = string.Empty;
                RejectQuestion(RegistrationStep.Nickname);
                ShowWarning(Strings.RegistrationNicknameNotAllowed);
                break;
            case RegistrationProblem.NicknameInUse:
                NicknameSuggestions = rejection.NicknameSuggestions;
                RejectQuestion(RegistrationStep.Nickname);
                ShowWarning(Strings.RegistrationNicknameInUse);
                break;
            case RegistrationProblem.EmailInUse:
                ReturnToQuestion(RegistrationStep.Email);
                IsEmailInUseDialogOpen = true;
                break;
            case RegistrationProblem.OutdatedTerms:
                ShowOutdatedTerms();
                break;
            default:
                throw new ArgumentOutOfRangeException(
                    nameof(rejection),
                    rejection.Problem,
                    "Unsupported registration problem.");
        }
    }

    private void ShowOutdatedTerms()
    {
        AreTermsOutdated = true;
        ShowWarning(Strings.RegistrationTermsOutdated);
    }

    private static RegistrationStep FindFirstRejectedStep(IReadOnlyList<AnswerField> rejectedFields)
    {
        IEnumerable<RegistrationStep> rejectedQuestions = rejectedFields
            .Select(ToRegistrationStep);
        return FindEarliestStep(rejectedQuestions);
    }

    private static RegistrationStep ToRegistrationStep(AnswerField field)
    {
        RegistrationStep question = _questionsByField.GetValueOrDefault(field, NoQuestion);
        if (question == NoQuestion)
        {
            throw new ArgumentOutOfRangeException(nameof(field), field, "Unsupported answer field.");
        }

        return question;
    }

    private void ReturnToQuestion(RegistrationStep question)
    {
        _isChangingFromReview = true;
        CurrentStep = question;
    }

    private void RejectQuestion(RegistrationStep question)
    {
        ReturnToQuestion(question);
        HasAnswerError = true;
    }

    private void ShowServerFailureDialog(string titleKey, string messageKey, bool canRetry)
    {
        DialogTitleKey = titleKey;
        DialogMessageKey = messageKey;
        CanRetry = canRetry;
        IsServerFailureDialogOpen = true;
    }
}
