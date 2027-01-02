using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Accounts;
using Bastion.Domain.Auditing;
using Bastion.Domain.Common;
using Bastion.Domain.Sessions;
using Bastion.Domain.Statistics;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Accounts.Login;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Friends.Search;
using Bastion.Server.Application.Mail;
using Bastion.Server.Application.Security;
using log4net;

namespace Bastion.Server.Application.Registrations;

/// <inheritdoc/>
public sealed class AccountRegistrationService : IAccountRegistrationService
{
    private const string FieldSeparator = ",";

    private static readonly ILog _logger = LogManager.GetLogger(typeof(AccountRegistrationService));
    private static readonly int _resendIntervalSeconds = (int)VerificationCodePolicy.ResendInterval.TotalSeconds;
    private static readonly RegistrationField[] _noRejectedFields = [];
    private static readonly string[] _noSuggestions = [];

    private static readonly RegistrationRejection _nicknameNotAllowed = new(
        RegistrationProblem.NicknameNotAllowed,
        _noRejectedFields,
        _noSuggestions);

    private static readonly RegistrationRejection _emailInUse = new(
        RegistrationProblem.EmailInUse,
        _noRejectedFields,
        _noSuggestions);

    private static readonly RegistrationRejection _outdatedTerms = new(
        RegistrationProblem.OutdatedTerms,
        _noRejectedFields,
        _noSuggestions);

    private readonly IUnitOfWork _unitOfWork;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IVerificationCodeGenerator _verificationCodeGenerator;
    private readonly IFriendCodeGenerator _friendCodeGenerator;
    private readonly IVerificationEmailSender _emailSender;
    private readonly IConcurrentChangeRetry _changeRetry;

    public AccountRegistrationService(
        IUnitOfWork unitOfWork,
        IPasswordHasher passwordHasher,
        IVerificationCodeGenerator verificationCodeGenerator,
        IFriendCodeGenerator friendCodeGenerator,
        IVerificationEmailSender emailSender,
        IConcurrentChangeRetry changeRetry)
    {
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(passwordHasher);
        ArgumentNullException.ThrowIfNull(verificationCodeGenerator);
        ArgumentNullException.ThrowIfNull(friendCodeGenerator);
        ArgumentNullException.ThrowIfNull(emailSender);
        ArgumentNullException.ThrowIfNull(changeRetry);

        _unitOfWork = unitOfWork;
        _passwordHasher = passwordHasher;
        _verificationCodeGenerator = verificationCodeGenerator;
        _friendCodeGenerator = friendCodeGenerator;
        _emailSender = emailSender;
        _changeRetry = changeRetry;
    }

    /// <inheritdoc/>
    public VerificationCodeDelivery Register(AccessAttempt attempt, RegistrationForm form)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(form);

        ClientVersionCheck.RequireSupported(attempt, _unitOfWork);
        string normalizedEmail = form.Email.ToLowerInvariant();
        RejectUnacceptableForm(form, normalizedEmail, attempt);
        Account account = CreatePendingAccount(form, normalizedEmail, attempt.OccurredAt);
        GeneratedToken generatedCode = _verificationCodeGenerator.Generate();
        Action register = () => SaveNewAccount(account, generatedCode.TokenHash);
        try
        {
            _unitOfWork.RunInTransaction(register);
        }
        catch (DuplicateAccountFieldException ex)
        {
            throw RejectDuplicateField(ex, form.Nickname, attempt);
        }

        VerificationCodeDelivery delivery = SendVerificationCode(account, generatedCode.Token, attempt.OccurredAt);
        AccessLogResult result = delivery == VerificationCodeDelivery.Sent
            ? AccessLogResult.RegistrationSucceeded
            : AccessLogResult.RegistrationMailFailed;
        RecordAccessLog(result, attempt, account.AccountId);
        return delivery;
    }

    /// <inheritdoc/>
    public NicknameCheck CheckNickname(string nickname)
    {
        ArgumentNullException.ThrowIfNull(nickname);

        if (!AccountPolicy.IsValidNickname(nickname))
        {
            return new NicknameCheck(NicknameAvailability.Invalid, _noSuggestions);
        }

        if (HasBannedNicknameTerm(nickname))
        {
            return new NicknameCheck(NicknameAvailability.NotAllowed, _noSuggestions);
        }

        if (_unitOfWork.Accounts.IsNicknameTaken(nickname))
        {
            List<string> suggestions = ListNicknameSuggestions(nickname);
            return new NicknameCheck(NicknameAvailability.InUse, suggestions);
        }

        return new NicknameCheck(NicknameAvailability.Available, _noSuggestions);
    }

    /// <inheritdoc/>
    public void VerifyEmail(AccessAttempt attempt, string enteredCode)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(enteredCode);

        if (!VerificationCodePolicy.IsValid(enteredCode))
        {
            throw new VerificationRejectedException(VerificationRejection.Invalid);
        }

        Account account = FindPendingAccount(attempt.EnteredIdentifier);
        VerificationCode pendingCode = FindPendingCode(account.AccountId);
        try
        {
            RedeemEnteredCode(account, pendingCode, enteredCode, attempt);
        }
        catch (ConcurrentChangeException ex)
        {
            _logger.Warn($"Another request changed the verification code first. AccountId={account.AccountId}", ex);
            throw new VerificationRejectedException(VerificationRejection.Invalid);
        }
    }

    /// <inheritdoc/>
    public VerificationCodeDelivery ResendVerificationCode(AccessAttempt attempt)
    {
        ArgumentNullException.ThrowIfNull(attempt);

        Account account = FindPendingAccount(attempt.EnteredIdentifier);
        int remainingSeconds = account.GetRemainingResendSeconds(attempt.OccurredAt);
        if (remainingSeconds > 0)
        {
            throw new VerificationResendThrottledException(remainingSeconds);
        }

        GeneratedToken generatedCode = _verificationCodeGenerator.Generate();
        DateTime? previousSentAt = account.LastVerificationSentAt;
        ReserveResend(account, attempt.OccurredAt);
        VerificationCodeDelivery delivery = DeliverVerificationCode(account, generatedCode.Token);
        if (delivery == VerificationCodeDelivery.NotSent)
        {
            account.RevertVerificationSent(previousSentAt);
            _unitOfWork.SaveChanges();
            return delivery;
        }

        Func<VerificationCodeDelivery> saveSentCode =
            () => SaveSentCode(account.AccountId, generatedCode.TokenHash, attempt.OccurredAt);
        return _changeRetry.Run(saveSentCode);
    }

    private void RejectUnacceptableForm(RegistrationForm form, string email, AccessAttempt attempt)
    {
        IReadOnlyList<RegistrationField> invalidFields = ListInvalidFields(form, email, attempt.OccurredAt);
        if (invalidFields.Count > 0)
        {
            LogRejectedData(invalidFields, attempt.Connection);
            var invalidData = new RegistrationRejection(RegistrationProblem.InvalidData, invalidFields, _noSuggestions);
            AccessAttempt recordedAttempt = HideIdentifierWhenBirthDateRejected(invalidFields, attempt);
            throw Reject(invalidData, recordedAttempt);
        }

        if (HasBannedNicknameTerm(form.Nickname))
        {
            throw Reject(_nicknameNotAllowed, attempt);
        }

        if (_unitOfWork.Accounts.IsNicknameTaken(form.Nickname))
        {
            throw RejectTakenNickname(form.Nickname, attempt);
        }

        if (_unitOfWork.Accounts.IsEmailTaken(email))
        {
            throw Reject(_emailInUse, attempt);
        }

        if (form.TermsVersion != TermsOfUse.CurrentVersion)
        {
            throw Reject(_outdatedTerms, attempt);
        }
    }

    private static IReadOnlyList<RegistrationField> ListInvalidFields(RegistrationForm form, string email, DateTime now)
    {
        var today = DateOnly.FromDateTime(now);
        List<RegistrationField> invalidFields = [];
        if (!AccountPolicy.IsSupportedLanguage(form.PreferredLanguage))
        {
            invalidFields.Add(RegistrationField.PreferredLanguage);
        }

        if (!IsBirthDateAccepted(form.BirthDate, today))
        {
            invalidFields.Add(RegistrationField.BirthDate);
        }

        if (!AccountPolicy.IsValidNickname(form.Nickname))
        {
            invalidFields.Add(RegistrationField.Nickname);
        }

        if (!AccountPolicy.IsValidEmail(email))
        {
            invalidFields.Add(RegistrationField.Email);
        }

        if (!IsPasswordAccepted(form.Password, form.Nickname, email))
        {
            invalidFields.Add(RegistrationField.Password);
        }

        if (!AccountPolicy.IsSupportedLanguage(form.TermsLanguage))
        {
            invalidFields.Add(RegistrationField.TermsLanguage);
        }

        return invalidFields;
    }

    private static bool IsBirthDateAccepted(DateOnly birthDate, DateOnly today)
    {
        bool isBirthDateAccepted = birthDate <= today;
        if (isBirthDateAccepted)
        {
            isBirthDateAccepted = AgePolicy.IsOldEnough(birthDate, today)
                && AgePolicy.IsUnderAgeLimit(birthDate, today);
        }

        return isBirthDateAccepted;
    }

    private static bool IsPasswordAccepted(string password, string nickname, string email)
    {
        PasswordShortfalls shortfalls = PasswordPolicy.FindShortfalls(password, nickname, email);
        return shortfalls == PasswordShortfalls.None;
    }

    private static void LogRejectedData(IReadOnlyList<RegistrationField> invalidFields, ClientConnection connection)
    {
        string fieldNames = string.Join(FieldSeparator, invalidFields);
        string message = $"The client sent data the server rejects. Fields={fieldNames}; "
            + $"ClientVersion={connection.ClientVersion}; IpAddress={connection.IpAddress}";
        _logger.Warn(message);
    }

    private static AccessAttempt HideIdentifierWhenBirthDateRejected(
        IReadOnlyList<RegistrationField> invalidFields,
        AccessAttempt attempt)
    {
        if (!invalidFields.Contains(RegistrationField.BirthDate))
        {
            return attempt;
        }

        return new AccessAttempt(string.Empty, attempt.Connection, attempt.OccurredAt);
    }

    private bool HasBannedNicknameTerm(string nickname)
    {
        IReadOnlyList<string> nicknameTerms = _unitOfWork.BannedWords.ListNicknameTerms();
        return NicknameFilter.HasBannedTerm(nickname, nicknameTerms);
    }

    private RegistrationRejectedException RejectTakenNickname(string nickname, AccessAttempt attempt)
    {
        IReadOnlyList<string> suggestions = ListNicknameSuggestions(nickname);
        var nicknameInUse = new RegistrationRejection(
            RegistrationProblem.NicknameInUse,
            _noRejectedFields,
            suggestions);
        return Reject(nicknameInUse, attempt);
    }

    private List<string> ListNicknameSuggestions(string nickname)
    {
        IReadOnlyList<string> nicknameTerms = _unitOfWork.BannedWords.ListNicknameTerms();
        IEnumerable<string> freeNicknames = NicknameSuggestionPolicy.ListCandidates(nickname)
            .Where(candidate => !NicknameFilter.HasBannedTerm(candidate, nicknameTerms))
            .Where(candidate => !_unitOfWork.Accounts.IsNicknameTaken(candidate))
            .Take(NicknameSuggestionPolicy.SuggestionCount);
        return [.. freeNicknames];
    }

    private RegistrationRejectedException Reject(RegistrationRejection rejection, AccessAttempt attempt)
    {
        RecordAccessLog(AccessLogResult.RegistrationRejected, attempt, accountId: null);
        return new RegistrationRejectedException(rejection);
    }

    private void RecordAccessLog(AccessLogResult result, AccessAttempt attempt, int? accountId)
    {
        var accessLog = new AccessLog(result, attempt, accountId);
        _unitOfWork.AccessLogs.Add(accessLog);
        _unitOfWork.SaveChanges();
        string message = $"Registration step processed. Result={result}; AccountId={accountId}";
        bool isSuccess = result is AccessLogResult.RegistrationSucceeded or AccessLogResult.AccountVerified;
        if (isSuccess)
        {
            _logger.Info(message);
            return;
        }

        _logger.Warn(message);
    }

    private Account CreatePendingAccount(RegistrationForm form, string email, DateTime now)
    {
        string friendCode = PlayerDirectory.DrawFreeFriendCode(_unitOfWork.Accounts, _friendCodeGenerator);
        NewPlayerAccount registration = ToNewPlayerAccount(form, email, friendCode);
        var account = new Account(registration, now);
        HashedPassword hashedPassword = _passwordHasher.HashNewPassword(form.Password);
        account.ChangePassword(hashedPassword.Hash, hashedPassword.Salt);
        return account;
    }

    private static NewPlayerAccount ToNewPlayerAccount(RegistrationForm form, string email, string friendCode)
    {
        var terms = new TermsAcceptance(form.TermsVersion, form.TermsLanguage);
        return new NewPlayerAccount
        {
            Nickname = form.Nickname,
            Email = email,
            BirthDate = form.BirthDate,
            PreferredLanguage = form.PreferredLanguage,
            FriendCode = friendCode,
            Terms = terms,
        };
    }

    private void SaveNewAccount(Account account, byte[] codeHash)
    {
        _unitOfWork.Accounts.Add(account);
        _unitOfWork.SaveChanges();
        IReadOnlyList<byte> activeGameModeIds = _unitOfWork.GameModes.ListActiveGameModeIds();
        foreach (byte gameModeId in activeGameModeIds)
        {
            var modeStatistic = ModeStatistic.StartFor(account.AccountId, gameModeId);
            _unitOfWork.ModeStatistics.Add(modeStatistic);
        }

        var verificationCode = VerificationCode.IssueForRegistration(account.AccountId, codeHash, account.RegisteredAt);
        _unitOfWork.VerificationCodes.Add(verificationCode);
        _unitOfWork.SaveChanges();
    }

    private Exception RejectDuplicateField(
        DuplicateAccountFieldException duplicate,
        string nickname,
        AccessAttempt attempt)
    {
        Exception rejection = duplicate.Field switch
        {
            AccountUniqueField.Nickname => RejectTakenNickname(nickname, attempt),
            AccountUniqueField.Email => Reject(_emailInUse, attempt),
            AccountUniqueField.FriendCode => new FriendCodeUnavailableException(
                                PlayerDirectory.FriendCodeTakenWhileSavingMessage,
                                duplicate),
            _ => throw new ArgumentOutOfRangeException(
                                nameof(duplicate),
                                duplicate.Field,
                                "The duplicated account field is not supported."),
        };
        return rejection;
    }

    private VerificationCodeDelivery SendVerificationCode(Account account, string code, DateTime now)
    {
        VerificationCodeDelivery delivery = DeliverVerificationCode(account, code);
        if (delivery == VerificationCodeDelivery.Sent)
        {
            account.RecordVerificationSent(now);
            _unitOfWork.SaveChanges();
        }

        return delivery;
    }

    private VerificationCodeDelivery DeliverVerificationCode(Account account, string code)
    {
        var verificationEmail = VerificationEmail.Create(account, code, VerificationEmailKind.Registration);
        try
        {
            _emailSender.Send(verificationEmail);
        }
        catch (VerificationEmailException ex)
        {
            _logger.Error($"The verification email could not be delivered. AccountId={account.AccountId}", ex);
            return VerificationCodeDelivery.NotSent;
        }

        return VerificationCodeDelivery.Sent;
    }

    private Account FindPendingAccount(string identifier)
    {
        Lookup<Account> foundAccount = _unitOfWork.Accounts.FindByLoginIdentifier(identifier);
        if (!foundAccount.IsFound)
        {
            throw new VerificationRejectedException(VerificationRejection.Invalid);
        }

        Account account = foundAccount.GetValue();
        if (account.AccountStatus != AccountStatus.Pending)
        {
            throw new VerificationRejectedException(VerificationRejection.Invalid);
        }

        return account;
    }

    private VerificationCode FindPendingCode(int accountId)
    {
        IReadOnlyList<VerificationCode> pendingCodes = ListPendingRegistrationCodes(accountId);
        if (pendingCodes.Count == 0)
        {
            throw new VerificationRejectedException(VerificationRejection.Invalid);
        }

        return pendingCodes[0];
    }

    private IReadOnlyList<VerificationCode> ListPendingRegistrationCodes(int accountId)
    {
        return _unitOfWork.VerificationCodes.ListPending(accountId, VerificationPurpose.Registration);
    }

    private void RedeemEnteredCode(
        Account account,
        VerificationCode pendingCode,
        string enteredCode,
        AccessAttempt attempt)
    {
        byte[] enteredCodeHash = _verificationCodeGenerator.Hash(enteredCode);
        if (!pendingCode.IsCodeHashCorrect(enteredCodeHash))
        {
            pendingCode.RecordFailedAttempt();
            _unitOfWork.SaveChanges();
            throw new VerificationRejectedException(VerificationRejection.Invalid);
        }

        if (pendingCode.IsExpiredAt(attempt.OccurredAt))
        {
            pendingCode.Invalidate();
            _unitOfWork.SaveChanges();
            throw new VerificationRejectedException(VerificationRejection.Expired);
        }

        ActivateAccount(account, pendingCode, attempt);
    }

    private void ActivateAccount(Account account, VerificationCode pendingCode, AccessAttempt attempt)
    {
        account.Activate();
        pendingCode.MarkUsed();
        RecordAccessLog(AccessLogResult.AccountVerified, attempt, account.AccountId);
    }

    private void ReserveResend(Account account, DateTime now)
    {
        account.RecordVerificationSent(now);
        try
        {
            _unitOfWork.SaveChanges();
        }
        catch (ConcurrentChangeException ex)
        {
            _logger.Warn($"Another request asked for a new code first. AccountId={account.AccountId}", ex);
            throw new VerificationResendThrottledException(_resendIntervalSeconds);
        }
    }

    private VerificationCodeDelivery SaveSentCode(int accountId, byte[] codeHash, DateTime issuedAt)
    {
        _unitOfWork.DiscardChanges();
        Action replaceCode = () => ReplacePendingCode(accountId, codeHash, issuedAt);
        _unitOfWork.RunInTransaction(replaceCode);
        return VerificationCodeDelivery.Sent;
    }

    private void ReplacePendingCode(int accountId, byte[] codeHash, DateTime issuedAt)
    {
        Account account = _unitOfWork.Accounts.FindById(accountId).GetValue();
        if (account.AccountStatus != AccountStatus.Pending)
        {
            return;
        }

        IReadOnlyList<VerificationCode> replacedCodes = ListPendingRegistrationCodes(accountId);
        foreach (VerificationCode replacedCode in replacedCodes)
        {
            replacedCode.Invalidate();
        }

        _unitOfWork.SaveChanges();
        var newCode = VerificationCode.IssueForRegistration(accountId, codeHash, issuedAt);
        _unitOfWork.VerificationCodes.Add(newCode);
        _unitOfWork.SaveChanges();
    }
}
