using System;
using Bastion.Domain.Accounts;
using Bastion.Domain.Auditing;
using Bastion.Domain.Common;
using Bastion.Server.Application.Accounts.Passwords;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Mail;
using Bastion.Server.Application.Sessions;
using log4net;

namespace Bastion.Server.Application.Accounts.TwoFactor;

/// <inheritdoc/>
public sealed class TwoFactorSettingsService : ITwoFactorSettingsService
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(TwoFactorSettingsService));

    private readonly IUnitOfWork _unitOfWork;
    private readonly ISessionVerifier _sessionVerifier;
    private readonly IPasswordVerifier _passwordVerifier;
    private readonly ITwoFactorVerifier _twoFactorVerifier;
    private readonly IAccountNoticeSender _noticeSender;

    public TwoFactorSettingsService(
        IUnitOfWork unitOfWork,
        ISessionVerifier sessionVerifier,
        IPasswordVerifier passwordVerifier,
        ITwoFactorVerifier twoFactorVerifier,
        IAccountNoticeSender noticeSender)
    {
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(sessionVerifier);
        ArgumentNullException.ThrowIfNull(passwordVerifier);
        ArgumentNullException.ThrowIfNull(twoFactorVerifier);
        ArgumentNullException.ThrowIfNull(noticeSender);

        _unitOfWork = unitOfWork;
        _sessionVerifier = sessionVerifier;
        _passwordVerifier = passwordVerifier;
        _twoFactorVerifier = twoFactorVerifier;
        _noticeSender = noticeSender;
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
        Func<AuthenticatorSetup> startSetup = () => StartSetup(account, attempt.OccurredAt);
        return _unitOfWork.RunInTransaction(startSetup);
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
        _noticeSender.Send(account, VerificationEmailKind.TwoFactorEnabledNotice);
    }

    /// <inheritdoc/>
    public void AbandonEnablingTwoFactor(SessionAttempt attempt, string verificationToken)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(verificationToken);

        ConnectedPlayer player = _sessionVerifier.VerifyRegistered(attempt.SessionToken, attempt.OccurredAt);
        Lookup<VerificationCode> foundStep = FindOwnStep(player, verificationToken);
        if (!foundStep.IsFound)
        {
            return;
        }

        _twoFactorVerifier.Cancel(foundStep.GetValue());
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
        Func<PendingVerification> startRemoval = () => StartRemoval(account, attempt.OccurredAt);
        return _unitOfWork.RunInTransaction(startRemoval);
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
        Lookup<VerificationCode> foundStep = FindOwnStep(player, verificationToken);
        if (!foundStep.IsFound)
        {
            return;
        }

        _twoFactorVerifier.Cancel(foundStep.GetValue());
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
        var passwordAttempt = new PasswordAttempt(password, attempt, PasswordUse.AccountSettings);
        if (!_passwordVerifier.CheckPassword(account, passwordAttempt))
        {
            throw new TwoFactorRejectedException(TwoFactorRejection.WrongPassword);
        }
    }

    private AuthenticatorSetup StartSetup(Account account, DateTime now)
    {
        PasswordLock.Acquire(account, _unitOfWork);
        if (account.IsTwoFactorEnabled)
        {
            throw new TwoFactorRejectedException(TwoFactorRejection.AlreadyEnabled);
        }

        return _twoFactorVerifier.StartSetup(account, now);
    }

    private PendingVerification StartRemoval(Account account, DateTime now)
    {
        PasswordLock.Acquire(account, _unitOfWork);
        if (!account.IsTwoFactorEnabled)
        {
            throw new TwoFactorRejectedException(TwoFactorRejection.AlreadyDisabled);
        }

        return _twoFactorVerifier.Start(account, now);
    }

    private Account VerifyOwnCode(SessionAttempt attempt, VerificationAnswer answer)
    {
        RequireOwnStep(attempt, answer.VerificationToken);
        var enteredCode = new EnteredAuthenticatorCode(answer, AuthenticatorCodeUse.AccountSettings);
        return _twoFactorVerifier.Verify(enteredCode, attempt.Connection, attempt.OccurredAt);
    }

    private void RequireOwnStep(SessionAttempt attempt, string verificationToken)
    {
        ConnectedPlayer player = _sessionVerifier.VerifyRegistered(attempt.SessionToken, attempt.OccurredAt);
        Lookup<VerificationCode> foundStep = FindOwnStep(player, verificationToken);
        if (!foundStep.IsFound)
        {
            throw new InvalidVerificationException();
        }
    }

    private void TurnOffTwoFactor(Account account, SessionAttempt attempt, AccessLogResult result)
    {
        account.DisableTwoFactor();
        AccessAttempt accessAttempt = ToAccessAttempt(account.Nickname, attempt);
        RecordAccessLog(result, accessAttempt, account.AccountId);
        _noticeSender.Send(account, VerificationEmailKind.TwoFactorRemovedNotice);
    }

    private Lookup<VerificationCode> FindOwnStep(ConnectedPlayer player, string verificationToken)
    {
        Lookup<VerificationCode> foundStep = _twoFactorVerifier.FindPending(verificationToken);
        if (foundStep.IsFound && foundStep.GetValue().AccountId != player.AccountId)
        {
            return Lookup.Missing<VerificationCode>($"AccountId={player.AccountId}");
        }

        return foundStep;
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
