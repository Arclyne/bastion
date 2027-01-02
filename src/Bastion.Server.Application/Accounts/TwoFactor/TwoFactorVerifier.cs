using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Accounts;
using Bastion.Domain.Auditing;
using Bastion.Domain.Common;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Mail;
using Bastion.Server.Application.Security;
using Bastion.Server.Application.Sessions;
using log4net;

namespace Bastion.Server.Application.Accounts.TwoFactor;

public sealed class TwoFactorVerifier : ITwoFactorVerifier
{
    private const int NoWaitSeconds = 0;
    private const string UnsupportedUseMessage = "Unsupported email code use.";

    private static readonly ILog _logger = LogManager.GetLogger(typeof(TwoFactorVerifier));
    private static readonly int _emailCodeIntervalSeconds = (int)VerificationCodePolicy.EmailCodeInterval.TotalSeconds;

    private readonly IUnitOfWork _unitOfWork;
    private readonly ISessionTokenGenerator _tokenGenerator;
    private readonly ITwoFactorProvider _twoFactorProvider;
    private readonly IVerificationCodeGenerator _codeGenerator;
    private readonly IVerificationEmailSender _emailSender;
    private readonly IConcurrentChangeRetry _changeRetry;
    private readonly ISessionChannelCloser _sessionChannelCloser;

    public TwoFactorVerifier(
        IUnitOfWork unitOfWork,
        ISessionTokenGenerator tokenGenerator,
        ITwoFactorProvider twoFactorProvider,
        IVerificationCodeGenerator codeGenerator,
        IVerificationEmailSender emailSender,
        IConcurrentChangeRetry changeRetry,
        ISessionChannelCloser sessionChannelCloser)
    {
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(tokenGenerator);
        ArgumentNullException.ThrowIfNull(twoFactorProvider);
        ArgumentNullException.ThrowIfNull(codeGenerator);
        ArgumentNullException.ThrowIfNull(emailSender);
        ArgumentNullException.ThrowIfNull(changeRetry);
        ArgumentNullException.ThrowIfNull(sessionChannelCloser);

        _unitOfWork = unitOfWork;
        _tokenGenerator = tokenGenerator;
        _twoFactorProvider = twoFactorProvider;
        _codeGenerator = codeGenerator;
        _emailSender = emailSender;
        _changeRetry = changeRetry;
        _sessionChannelCloser = sessionChannelCloser;
    }

    public AuthenticatorSetup StartSetup(Account account, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(account);

        AuthenticatorKey key = _twoFactorProvider.CreateKey(account.Nickname);
        account.StartTwoFactorSetup(key.StoredSecret);
        PendingVerification pendingVerification = Start(account, now);
        return new AuthenticatorSetup(key.SetupUri, key.ManualEntryKey, pendingVerification);
    }

    public PendingVerification Start(Account account, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(account);

        InvalidatePendingCodes(account.AccountId, VerificationPurpose.TwoFactor);
        InvalidatePendingCodes(account.AccountId, VerificationPurpose.EmailCode);
        GeneratedToken verificationToken = _tokenGenerator.Generate();
        DateTime expiresAt = now + VerificationCodePolicy.TwoFactorValidity;
        var verificationCode = new VerificationCode(
            account.AccountId,
            VerificationPurpose.TwoFactor,
            verificationToken.TokenHash,
            now,
            expiresAt);
        _unitOfWork.VerificationCodes.Add(verificationCode);
        _unitOfWork.SaveChanges();
        _logger.Info($"Authenticator code requested. AccountId={account.AccountId}");
        return new PendingVerification(verificationToken.Token, expiresAt);
    }

    public Lookup<VerificationCode> FindPending(string verificationToken)
    {
        ArgumentNullException.ThrowIfNull(verificationToken);

        byte[] tokenHash = _tokenGenerator.Hash(verificationToken);
        return _unitOfWork.VerificationCodes.FindPending(tokenHash, VerificationPurpose.TwoFactor);
    }

    public Account Verify(EnteredAuthenticatorCode enteredCode, ClientConnection connection, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(enteredCode);
        ArgumentNullException.ThrowIfNull(connection);

        VerificationCode twoFactorStep = GetPending(enteredCode.VerificationToken);
        Account account = FindAccount(twoFactorStep.AccountId);
        var attempt = new AccessAttempt(account.Nickname, connection, now);
        RequireUnexpiredStep(twoFactorStep, account, attempt);
        RequireUnlockedAccount(twoFactorStep, account, attempt);
        byte[] storedSecret = account.GetTwoFactorSecret();
        long timeStep = _twoFactorProvider.FindMatchingTimeStep(storedSecret, enteredCode.Code, attempt.OccurredAt);
        bool isFromSettings = enteredCode.Use == AuthenticatorCodeUse.AccountSettings;
        if (timeStep == ITwoFactorProvider.NoMatchingTimeStep)
        {
            var wrongCode = new RejectedCode(twoFactorStep, account, attempt, isFromSettings);
            int remainingAttempts = CountFailedCode(wrongCode);
            throw new TwoFactorCodeRejectedException(TwoFactorCodeRejection.WrongCode, remainingAttempts);
        }

        if (account.IsTimeStepUsed(timeStep))
        {
            var usedCode = new RejectedCode(twoFactorStep, account, attempt, isFromSettings);
            int remainingAttempts = CountFailedCode(usedCode);
            throw new TwoFactorCodeRejectedException(TwoFactorCodeRejection.CodeAlreadyUsed, remainingAttempts);
        }

        twoFactorStep.MarkUsed();
        InvalidatePendingCodes(account.AccountId, VerificationPurpose.EmailCode);
        account.RecordTwoFactorStep(timeStep);
        return account;
    }

    public void SendEmailCode(RequestedEmailCode requestedCode, ClientConnection connection, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(requestedCode);
        ArgumentNullException.ThrowIfNull(connection);

        VerificationCode twoFactorStep = GetUsable(requestedCode.VerificationToken, now);
        Account account = FindAccount(twoFactorStep.AccountId);
        var attempt = new AccessAttempt(account.Nickname, connection, now);
        RequireUnlockedAccount(twoFactorStep, account, attempt);
        RequireEnabledTwoFactor(account);
        RequireSendAllowed(account, now);
        GeneratedToken generatedCode = _codeGenerator.Generate();
        VerificationEmail email = ComposeEmail(account, generatedCode.Token, requestedCode.Use);
        DateTime? previousSentAt = account.LastVerificationSentAt;
        ReserveEmailCode(account, now);
        try
        {
            _emailSender.Send(email);
        }
        catch (VerificationEmailException ex)
        {
            _logger.Error($"The email code could not be delivered. AccountId={account.AccountId}", ex);
            account.RevertVerificationSent(previousSentAt);
            SaveAccessLog(SelectNotSentResult(requestedCode.Use), attempt, account.AccountId);
            throw new EmailCodeNotSentException(EmailCodeNotSentReason.DeliveryFailed, NoWaitSeconds, ex);
        }

        _logger.Info($"Email code delivered. Use={requestedCode.Use}; AccountId={account.AccountId}");
        Func<AccessLogResult> saveSentCode = () => SaveSentCode(requestedCode, generatedCode.TokenHash, attempt);
        AccessLogResult sentResult = _changeRetry.Run(saveSentCode);
        _logger.Info($"Email code saved. Result={sentResult}; AccountId={account.AccountId}");
    }

    public Account VerifyEmailCode(EnteredEmailCode enteredCode, ClientConnection connection, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(enteredCode);
        ArgumentNullException.ThrowIfNull(connection);

        VerificationCode twoFactorStep = GetPending(enteredCode.VerificationToken);
        Account account = FindAccount(twoFactorStep.AccountId);
        var attempt = new AccessAttempt(account.Nickname, connection, now);
        RequireUnexpiredStep(twoFactorStep, account, attempt);
        RequireUnlockedAccount(twoFactorStep, account, attempt);
        Lookup<VerificationCode> foundEmailCode = FindPendingEmailCode(account.AccountId);
        byte[] enteredCodeHash = _codeGenerator.Hash(enteredCode.Code);
        if (!IsMatchingEmailCode(foundEmailCode, enteredCodeHash, now))
        {
            AddAccessLog(SelectRejectedResult(enteredCode.Use), attempt, account.AccountId);
            bool isFromSettings = enteredCode.Use == EmailCodeUse.TwoFactorRemoval;
            var wrongCode = new RejectedCode(twoFactorStep, account, attempt, isFromSettings);
            int remainingAttempts = CountFailedCode(wrongCode);
            throw new TwoFactorCodeRejectedException(TwoFactorCodeRejection.WrongCode, remainingAttempts);
        }

        VerificationCode emailCode = foundEmailCode.GetValue();
        emailCode.MarkUsed();
        twoFactorStep.MarkUsed();
        account.ClearFailedTwoFactorCodes();
        return account;
    }

    public void Cancel(VerificationCode twoFactorStep)
    {
        ArgumentNullException.ThrowIfNull(twoFactorStep);

        twoFactorStep.Invalidate();
        InvalidatePendingCodes(twoFactorStep.AccountId, VerificationPurpose.EmailCode);
    }

    private void InvalidatePendingCodes(int accountId, VerificationPurpose purpose)
    {
        IReadOnlyList<VerificationCode> pendingCodes = _unitOfWork.VerificationCodes.ListPending(accountId, purpose);
        foreach (VerificationCode pendingCode in pendingCodes)
        {
            pendingCode.Invalidate();
        }
    }

    private VerificationCode GetPending(string verificationToken)
    {
        Lookup<VerificationCode> foundVerification = FindPending(verificationToken);
        if (!foundVerification.IsFound)
        {
            throw new InvalidVerificationException();
        }

        return foundVerification.GetValue();
    }

    private VerificationCode GetUsable(string verificationToken, DateTime now)
    {
        VerificationCode twoFactorStep = GetPending(verificationToken);
        if (!twoFactorStep.IsUsableAt(now))
        {
            Cancel(twoFactorStep);
            _unitOfWork.SaveChanges();
            throw new InvalidVerificationException();
        }

        return twoFactorStep;
    }

    private Account FindAccount(int accountId)
    {
        Lookup<Account> foundAccount = _unitOfWork.Accounts.FindById(accountId);
        return foundAccount.GetValue();
    }

    private void RequireUnexpiredStep(VerificationCode twoFactorStep, Account account, AccessAttempt attempt)
    {
        if (twoFactorStep.IsUsableAt(attempt.OccurredAt))
        {
            return;
        }

        Cancel(twoFactorStep);
        RecordFailure(AccessLogResult.TwoFactorFailed, attempt, account.AccountId);
        throw new InvalidVerificationException();
    }

    private void RequireUnlockedAccount(VerificationCode twoFactorStep, Account account, AccessAttempt attempt)
    {
        if (!account.IsLockedAt(attempt.OccurredAt))
        {
            return;
        }

        Cancel(twoFactorStep);
        SaveAccessLog(AccessLogResult.AccountLocked, attempt, account.AccountId);
        _logger.Warn($"Second factor step closed for a locked account. AccountId={account.AccountId}");
        throw AccountRestrictedException.ForLockedAccount(account, attempt.OccurredAt);
    }

    private static void RequireEnabledTwoFactor(Account account)
    {
        if (!account.IsTwoFactorEnabled)
        {
            _logger.Warn($"Email code asked while turning on the second factor. AccountId={account.AccountId}");
            throw new InvalidVerificationException();
        }
    }

    private static void RequireSendAllowed(Account account, DateTime now)
    {
        int remainingSeconds = account.GetRemainingEmailCodeSeconds(now);
        if (remainingSeconds > 0)
        {
            _logger.Warn($"Email code asked too soon. AccountId={account.AccountId}");
            throw new EmailCodeNotSentException(EmailCodeNotSentReason.TooSoon, remainingSeconds);
        }
    }

    private void ReserveEmailCode(Account account, DateTime now)
    {
        account.RecordVerificationSent(now);
        try
        {
            _unitOfWork.SaveChanges();
        }
        catch (ConcurrentChangeException ex)
        {
            _logger.Warn($"Another request sent an email code first. AccountId={account.AccountId}", ex);
            throw new EmailCodeNotSentException(EmailCodeNotSentReason.TooSoon, _emailCodeIntervalSeconds, ex);
        }
    }

    private AccessLogResult SaveSentCode(RequestedEmailCode requestedCode, byte[] codeHash, AccessAttempt attempt)
    {
        _unitOfWork.DiscardChanges();
        Func<AccessLogResult> replaceEmailCode = () => ReplaceEmailCode(requestedCode, codeHash, attempt);
        return _unitOfWork.RunInTransaction(replaceEmailCode);
    }

    private AccessLogResult ReplaceEmailCode(RequestedEmailCode requestedCode, byte[] codeHash, AccessAttempt attempt)
    {
        LockAccountOfStep(requestedCode.VerificationToken);
        VerificationCode twoFactorStep = GetPending(requestedCode.VerificationToken);
        InvalidatePendingCodes(twoFactorStep.AccountId, VerificationPurpose.EmailCode);
        _unitOfWork.SaveChanges();
        var emailCode = VerificationCode.IssueEmailCode(twoFactorStep, codeHash, attempt.OccurredAt);
        _unitOfWork.VerificationCodes.Add(emailCode);
        AccessLogResult sentResult = SelectSentResult(requestedCode.Use);
        SaveAccessLog(sentResult, attempt, twoFactorStep.AccountId);
        return sentResult;
    }

    private void LockAccountOfStep(string verificationToken)
    {
        VerificationCode twoFactorStep = GetPending(verificationToken);
        _unitOfWork.Accounts.LockForUpdate(twoFactorStep.AccountId);
    }

    private static VerificationEmail ComposeEmail(Account account, string code, EmailCodeUse use)
    {
        VerificationEmailKind kind = SelectEmailKind(use);
        var email = VerificationEmail.Create(account, code, kind);
        return email;
    }

    private Lookup<VerificationCode> FindPendingEmailCode(int accountId)
    {
        IReadOnlyList<VerificationCode> pendingCodes =
            _unitOfWork.VerificationCodes.ListPending(accountId, VerificationPurpose.EmailCode);
        VerificationCode? pendingCode = pendingCodes.FirstOrDefault();
        return Lookup.FromNullable(pendingCode, $"AccountId={accountId}");
    }

    private static bool IsMatchingEmailCode(
        Lookup<VerificationCode> foundEmailCode,
        byte[] enteredCodeHash,
        DateTime now)
    {
        if (!foundEmailCode.IsFound)
        {
            return false;
        }

        VerificationCode emailCode = foundEmailCode.GetValue();
        return emailCode.IsUsableAt(now) && emailCode.IsCodeHashCorrect(enteredCodeHash);
    }

    private int CountFailedCode(RejectedCode rejectedCode)
    {
        VerificationCode twoFactorStep = rejectedCode.TwoFactorStep;
        Account account = rejectedCode.Account;
        AccessAttempt attempt = rejectedCode.Attempt;
        twoFactorStep.RecordFailedAttempt();
        int remainingAttempts = twoFactorStep.GetRemainingAttempts();
        bool isFailureCounted = account.RecordFailedTwoFactorCode(attempt.OccurredAt);
        bool isLocked = account.IsLockedAt(attempt.OccurredAt);
        if (isLocked && remainingAttempts > 0)
        {
            twoFactorStep.Invalidate();
        }

        if (isLocked || remainingAttempts == 0)
        {
            InvalidatePendingCodes(account.AccountId, VerificationPurpose.EmailCode);
        }

        if (isLocked && rejectedCode.IsFromSettings)
        {
            ActiveSessions.CloseAll(account, attempt.OccurredAt, _unitOfWork);
        }

        SaveFailedCode(isFailureCounted || remainingAttempts == 0, attempt, account.AccountId);
        if (isLocked)
        {
            throw EndLockedStep(rejectedCode);
        }

        if (remainingAttempts == 0)
        {
            throw new TwoFactorCodeRejectedException(TwoFactorCodeRejection.AttemptsExhausted);
        }

        return remainingAttempts;
    }

    private AccountRestrictedException EndLockedStep(RejectedCode rejectedCode)
    {
        Account account = rejectedCode.Account;
        DateTime lockedAt = rejectedCode.Attempt.OccurredAt;
        if (!rejectedCode.IsFromSettings)
        {
            return AccountRestrictedException.ForLockedAccount(account, lockedAt);
        }

        _sessionChannelCloser.CloseAccountChannels(account.AccountId);
        return AccountRestrictedException.ForLockStarted(account, lockedAt);
    }

    private void SaveFailedCode(bool isRecorded, AccessAttempt attempt, int accountId)
    {
        if (isRecorded)
        {
            RecordFailure(AccessLogResult.TwoFactorFailed, attempt, accountId);
            return;
        }

        _unitOfWork.SaveChanges();
    }

    private void RecordFailure(AccessLogResult result, AccessAttempt attempt, int accountId)
    {
        SaveAccessLog(result, attempt, accountId);
        _logger.Warn($"Second factor code not accepted. Result={result}; AccountId={accountId}");
    }

    private void SaveAccessLog(AccessLogResult result, AccessAttempt attempt, int accountId)
    {
        AddAccessLog(result, attempt, accountId);
        _unitOfWork.SaveChanges();
    }

    private void AddAccessLog(AccessLogResult result, AccessAttempt attempt, int accountId)
    {
        var accessLog = new AccessLog(result, attempt, accountId);
        _unitOfWork.AccessLogs.Add(accessLog);
    }

    private static AccessLogResult SelectSentResult(EmailCodeUse use)
    {
        return use switch
        {
            EmailCodeUse.LogIn => AccessLogResult.LoginEmailCodeSent,
            EmailCodeUse.TwoFactorRemoval => AccessLogResult.RemovalEmailCodeSent,
            _ => throw new ArgumentOutOfRangeException(nameof(use), use, UnsupportedUseMessage),
        };
    }

    private static AccessLogResult SelectNotSentResult(EmailCodeUse use)
    {
        return use switch
        {
            EmailCodeUse.LogIn => AccessLogResult.LoginEmailCodeNotSent,
            EmailCodeUse.TwoFactorRemoval => AccessLogResult.RemovalEmailCodeNotSent,
            _ => throw new ArgumentOutOfRangeException(nameof(use), use, UnsupportedUseMessage),
        };
    }

    private static AccessLogResult SelectRejectedResult(EmailCodeUse use)
    {
        return use switch
        {
            EmailCodeUse.LogIn => AccessLogResult.LoginEmailCodeRejected,
            EmailCodeUse.TwoFactorRemoval => AccessLogResult.RemovalEmailCodeRejected,
            _ => throw new ArgumentOutOfRangeException(nameof(use), use, UnsupportedUseMessage),
        };
    }

    private static VerificationEmailKind SelectEmailKind(EmailCodeUse use)
    {
        return use switch
        {
            EmailCodeUse.LogIn => VerificationEmailKind.LogIn,
            EmailCodeUse.TwoFactorRemoval => VerificationEmailKind.TwoFactorRemoval,
            _ => throw new ArgumentOutOfRangeException(nameof(use), use, UnsupportedUseMessage),
        };
    }
}
