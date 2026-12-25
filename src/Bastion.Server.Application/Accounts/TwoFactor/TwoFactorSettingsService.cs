using System;
using Bastion.Domain.Accounts;
using Bastion.Domain.Auditing;
using Bastion.Domain.Common;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Mail;
using Bastion.Server.Application.Security;
using Bastion.Server.Application.Sessions;
using log4net;

namespace Bastion.Server.Application.Accounts.TwoFactor;

/// <inheritdoc/>
public sealed class TwoFactorSettingsService : ITwoFactorSettingsService
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(TwoFactorSettingsService));

    private readonly IUnitOfWork _unitOfWork;
    private readonly ISessionVerifier _sessionVerifier;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITwoFactorVerifier _twoFactorVerifier;
    private readonly IVerificationEmailSender _emailSender;

    public TwoFactorSettingsService(
        IUnitOfWork unitOfWork,
        ISessionVerifier sessionVerifier,
        IPasswordHasher passwordHasher,
        ITwoFactorVerifier twoFactorVerifier,
        IVerificationEmailSender emailSender)
    {
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(sessionVerifier);
        ArgumentNullException.ThrowIfNull(passwordHasher);
        ArgumentNullException.ThrowIfNull(twoFactorVerifier);
        ArgumentNullException.ThrowIfNull(emailSender);

        _unitOfWork = unitOfWork;
        _sessionVerifier = sessionVerifier;
        _passwordHasher = passwordHasher;
        _twoFactorVerifier = twoFactorVerifier;
        _emailSender = emailSender;
    }

    /// <inheritdoc/>
    public bool IsTwoFactorEnabled(string sessionToken, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        ConnectedPlayer player = _sessionVerifier.VerifyRegistered(sessionToken, now);
        Account account = FindAccount(player.AccountId);
        return account.IsTwoFactorEnabled;
    }

    /// <inheritdoc/>
    public AuthenticatorSetup StartEnablingTwoFactor(SessionAttempt attempt, string password)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(password);

        ConnectedPlayer player = _sessionVerifier.VerifyRegistered(attempt.SessionToken, attempt.OccurredAt);
        Account account = FindAccount(player.AccountId);
        if (account.IsTwoFactorEnabled)
        {
            throw new TwoFactorRejectedException(TwoFactorRejection.AlreadyEnabled);
        }

        AccessAttempt accessAttempt = ToAccessAttempt(player.Nickname, attempt);
        RequirePassword(account, accessAttempt, password);
        return _twoFactorVerifier.StartSetup(account, attempt.OccurredAt);
    }

    /// <inheritdoc/>
    public void CompleteEnablingTwoFactor(SessionAttempt attempt, VerificationAnswer answer)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(answer);

        Account account = VerifyOwnCode(attempt, answer);
        account.EnableTwoFactor();
        AccessAttempt accessAttempt = ToAccessAttempt(account.Nickname, attempt);
        RecordAccessLog(AccessLogResult.TwoFactorEnabled, accessAttempt, account.AccountId);
    }

    /// <inheritdoc/>
    public void AbandonEnablingTwoFactor(SessionAttempt attempt, string verificationToken)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(verificationToken);

        ConnectedPlayer player = _sessionVerifier.VerifyRegistered(attempt.SessionToken, attempt.OccurredAt);
        InvalidateOwnVerification(player, verificationToken);
        Account account = FindAccount(player.AccountId);
        account.CancelTwoFactorSetup();
        _unitOfWork.SaveChanges();
    }

    /// <inheritdoc/>
    public PendingVerification StartDisablingTwoFactor(SessionAttempt attempt, string password)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(password);

        ConnectedPlayer player = _sessionVerifier.VerifyRegistered(attempt.SessionToken, attempt.OccurredAt);
        Account account = FindAccount(player.AccountId);
        if (!account.IsTwoFactorEnabled)
        {
            throw new TwoFactorRejectedException(TwoFactorRejection.AlreadyDisabled);
        }

        AccessAttempt accessAttempt = ToAccessAttempt(player.Nickname, attempt);
        RequirePassword(account, accessAttempt, password);
        return _twoFactorVerifier.Start(account, attempt.OccurredAt);
    }

    /// <inheritdoc/>
    public void CompleteDisablingTwoFactor(SessionAttempt attempt, VerificationAnswer answer)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(answer);

        Account account = VerifyOwnCode(attempt, answer);
        TurnOffTwoFactor(account, attempt, AccessLogResult.TwoFactorDisabled);
    }

    /// <inheritdoc/>
    public void SendRemovalEmailCode(SessionAttempt attempt, string verificationToken)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(verificationToken);

        RequireOwnStep(attempt, verificationToken);
        var requestedCode = new RequestedEmailCode(verificationToken, EmailCodeUse.TwoFactorRemoval);
        _twoFactorVerifier.SendEmailCode(requestedCode, attempt.Connection, attempt.OccurredAt);
    }

    /// <inheritdoc/>
    public void CompleteDisablingWithEmailCode(SessionAttempt attempt, VerificationAnswer answer)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(answer);

        RequireOwnStep(attempt, answer.VerificationToken);
        var enteredCode = new EnteredEmailCode(answer.VerificationToken, answer.Code, EmailCodeUse.TwoFactorRemoval);
        Account account = _twoFactorVerifier.VerifyEmailCode(enteredCode, attempt.Connection, attempt.OccurredAt);
        TurnOffTwoFactor(account, attempt, AccessLogResult.TwoFactorDisabledByEmail);
    }

    /// <inheritdoc/>
    public void AbandonDisablingTwoFactor(SessionAttempt attempt, string verificationToken)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(verificationToken);

        ConnectedPlayer player = _sessionVerifier.VerifyRegistered(attempt.SessionToken, attempt.OccurredAt);
        InvalidateOwnVerification(player, verificationToken);
        _unitOfWork.SaveChanges();
    }

    private Account FindAccount(int accountId)
    {
        Lookup<Account> foundAccount = _unitOfWork.Accounts.FindById(accountId);
        return foundAccount.GetValue();
    }

    private static AccessAttempt ToAccessAttempt(string nickname, SessionAttempt attempt)
    {
        return new AccessAttempt(nickname, attempt.Connection, attempt.OccurredAt);
    }

    private void RequirePassword(Account account, AccessAttempt attempt, string password)
    {
        if (account.IsLockedAt(attempt.OccurredAt))
        {
            RecordAccessLog(AccessLogResult.AccountLocked, attempt, account.AccountId);
            throw AccountRestrictedException.ForLockedAccount(account, attempt.OccurredAt);
        }

        if (!_passwordHasher.IsPasswordCorrect(password, account.PasswordHash, account.PasswordSalt))
        {
            throw RejectPassword(account, attempt);
        }
    }

    private Exception RejectPassword(Account account, AccessAttempt attempt)
    {
        account.RecordFailedLogin(attempt.OccurredAt);
        RecordAccessLog(AccessLogResult.WrongPassword, attempt, account.AccountId);
        if (account.IsLockedAt(attempt.OccurredAt))
        {
            return AccountRestrictedException.ForLockedAccount(account, attempt.OccurredAt);
        }

        return new TwoFactorRejectedException(TwoFactorRejection.WrongPassword);
    }

    private Account VerifyOwnCode(SessionAttempt attempt, VerificationAnswer answer)
    {
        RequireOwnStep(attempt, answer.VerificationToken);
        return _twoFactorVerifier.Verify(answer, attempt.Connection, attempt.OccurredAt);
    }

    private void RequireOwnStep(SessionAttempt attempt, string verificationToken)
    {
        ConnectedPlayer player = _sessionVerifier.VerifyRegistered(attempt.SessionToken, attempt.OccurredAt);
        RequireOwnVerification(player, verificationToken);
    }

    private void TurnOffTwoFactor(Account account, SessionAttempt attempt, AccessLogResult result)
    {
        account.DisableTwoFactor();
        AccessAttempt accessAttempt = ToAccessAttempt(account.Nickname, attempt);
        RecordAccessLog(result, accessAttempt, account.AccountId);
        SendRemovalNotice(account);
    }

    private void SendRemovalNotice(Account account)
    {
        var notice = VerificationEmail.Create(account, string.Empty, VerificationEmailKind.TwoFactorRemovedNotice);
        try
        {
            _emailSender.Send(notice);
        }
        catch (VerificationEmailException ex)
        {
            _logger.Error($"The notice of the second factor removal could not be delivered. AccountId={account.AccountId}", ex);
        }
    }

    private void RequireOwnVerification(ConnectedPlayer player, string verificationToken)
    {
        Lookup<VerificationCode> foundVerification = _twoFactorVerifier.FindPending(verificationToken);
        if (!foundVerification.IsFound)
        {
            throw new InvalidVerificationException();
        }

        VerificationCode verificationCode = foundVerification.GetValue();
        if (verificationCode.AccountId != player.AccountId)
        {
            throw new InvalidVerificationException();
        }
    }

    private void InvalidateOwnVerification(ConnectedPlayer player, string verificationToken)
    {
        Lookup<VerificationCode> foundVerification = _twoFactorVerifier.FindPending(verificationToken);
        if (!foundVerification.IsFound)
        {
            return;
        }

        VerificationCode verificationCode = foundVerification.GetValue();
        if (verificationCode.AccountId != player.AccountId)
        {
            return;
        }

        _twoFactorVerifier.Cancel(verificationCode);
    }

    private void RecordAccessLog(AccessLogResult result, AccessAttempt attempt, int accountId)
    {
        var accessLog = new AccessLog(result, attempt, accountId);
        _unitOfWork.AccessLogs.Add(accessLog);
        _unitOfWork.SaveChanges();
        string message = $"Second factor change processed. Result={result}; AccountId={accountId}";
        bool isChangeApplied = result == AccessLogResult.TwoFactorEnabled
            || result == AccessLogResult.TwoFactorDisabled
            || result == AccessLogResult.TwoFactorDisabledByEmail;
        if (isChangeApplied)
        {
            _logger.Info(message);
            return;
        }

        _logger.Warn(message);
    }
}
