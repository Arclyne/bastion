using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Accounts;
using Bastion.Domain.Auditing;
using Bastion.Domain.Common;
using Bastion.Domain.Moderation;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts.Passwords;
using Bastion.Server.Application.Accounts.TwoFactor;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Security;
using log4net;

namespace Bastion.Server.Application.Accounts.Login;

/// <inheritdoc/>
public sealed class LoginService : ILoginService
{
    private const AccountRestriction NoRestriction = (AccountRestriction)(-1);

    private static readonly ILog _logger = LogManager.GetLogger(typeof(LoginService));

    private static readonly IReadOnlyDictionary<AccountStatus, AccountRestriction> _restrictionsByStatus =
        new Dictionary<AccountStatus, AccountRestriction>
        {
            [AccountStatus.Pending] = AccountRestriction.Pending,
            [AccountStatus.Suspended] = AccountRestriction.Suspended,
            [AccountStatus.Banned] = AccountRestriction.Banned,
        };

    private readonly IUnitOfWork _unitOfWork;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IPasswordVerifier _passwordVerifier;
    private readonly ISessionTokenGenerator _tokenGenerator;
    private readonly ITwoFactorVerifier _twoFactorVerifier;

    public LoginService(
        IUnitOfWork unitOfWork,
        IPasswordHasher passwordHasher,
        IPasswordVerifier passwordVerifier,
        ISessionTokenGenerator tokenGenerator,
        ITwoFactorVerifier twoFactorVerifier)
    {
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(passwordHasher);
        ArgumentNullException.ThrowIfNull(passwordVerifier);
        ArgumentNullException.ThrowIfNull(tokenGenerator);
        ArgumentNullException.ThrowIfNull(twoFactorVerifier);

        _unitOfWork = unitOfWork;
        _passwordHasher = passwordHasher;
        _passwordVerifier = passwordVerifier;
        _tokenGenerator = tokenGenerator;
        _twoFactorVerifier = twoFactorVerifier;
    }

    /// <inheritdoc/>
    public LoggedInPlayer LogIn(AccessAttempt attempt, string password)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(password);

        ClientVersionCheck.RequireSupported(attempt, _unitOfWork);
        Lookup<Account> foundAccount = _unitOfWork.Accounts.FindByLoginIdentifier(attempt.EnteredIdentifier);
        if (!foundAccount.IsFound || !foundAccount.GetValue().HasPassword())
        {
            throw RejectUnknownAccount(password, attempt);
        }

        Account account = foundAccount.GetValue();
        var passwordAttempt = new PasswordAttempt(password, attempt, PasswordUse.LogIn);
        if (!_passwordVerifier.CheckPassword(account, passwordAttempt))
        {
            throw new InvalidCredentialsException();
        }

        return AdmitByAccountStatus(account, attempt);
    }

    /// <inheritdoc/>
    public LoggedInPlayer CompleteLogIn(VerificationAnswer answer, ClientConnection connection, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(answer);
        ArgumentNullException.ThrowIfNull(connection);

        var enteredCode = new EnteredAuthenticatorCode(answer, AuthenticatorCodeUse.LogIn);
        Account account = _twoFactorVerifier.Verify(enteredCode, connection, now);
        account.RecordSuccessfulLogin();
        var attempt = new AccessAttempt(account.Nickname, connection, now);
        RejectRestrictedAccount(account, attempt);
        return OpenSession(account, attempt, AccessLogResult.LoginSucceeded);
    }

    /// <inheritdoc/>
    public void SendEmailCode(string verificationToken, ClientConnection connection, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(verificationToken);
        ArgumentNullException.ThrowIfNull(connection);

        var requestedCode = new RequestedEmailCode(verificationToken, EmailCodeUse.LogIn);
        _twoFactorVerifier.SendEmailCode(requestedCode, connection, now);
    }

    /// <inheritdoc/>
    public LoggedInPlayer CompleteLogInWithEmailCode(VerificationAnswer answer, ClientConnection connection, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(answer);
        ArgumentNullException.ThrowIfNull(connection);

        var enteredCode = new EnteredEmailCode(answer.VerificationToken, answer.Code, EmailCodeUse.LogIn);
        Account account = _twoFactorVerifier.VerifyEmailCode(enteredCode, connection, now);
        account.RecordSuccessfulLogin();
        var attempt = new AccessAttempt(account.Nickname, connection, now);
        RejectRestrictedAccount(account, attempt);
        return OpenSession(account, attempt, AccessLogResult.LoginSucceededByEmail);
    }

    /// <inheritdoc/>
    public void AbandonLogIn(string verificationToken, ClientConnection connection, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(verificationToken);
        ArgumentNullException.ThrowIfNull(connection);

        Lookup<VerificationCode> foundVerification = _twoFactorVerifier.FindPending(verificationToken);
        if (!foundVerification.IsFound)
        {
            return;
        }

        VerificationCode verificationCode = foundVerification.GetValue();
        _twoFactorVerifier.Cancel(verificationCode);
        Lookup<Account> foundAccount = _unitOfWork.Accounts.FindById(verificationCode.AccountId);
        Account account = foundAccount.GetValue();
        var attempt = new AccessAttempt(account.Nickname, connection, now);
        RecordAccessLog(AccessLogResult.LoginAbandoned, attempt, account.AccountId);
    }

    private InvalidCredentialsException RejectUnknownAccount(string password, AccessAttempt attempt)
    {
        _passwordHasher.SimulatePasswordCheck(password);
        RecordAccessLog(AccessLogResult.AccountNotFound, attempt, accountId: null);
        return new InvalidCredentialsException();
    }

    private LoggedInPlayer AdmitByAccountStatus(Account account, AccessAttempt attempt)
    {
        RejectRestrictedAccount(account, attempt);
        return AdmitActiveAccount(account, attempt);
    }

    private void RejectRestrictedAccount(Account account, AccessAttempt attempt)
    {
        AlignStatusWithSanctions(account, attempt.OccurredAt);
        if (account.AccountStatus == AccountStatus.Active)
        {
            return;
        }

        if (account.AccountStatus == AccountStatus.Deleted)
        {
            RecordAccessLog(AccessLogResult.AccountNotFound, attempt, account.AccountId);
            throw new InvalidCredentialsException();
        }

        throw RestrictByAccountStatus(account, attempt);
    }

    private void AlignStatusWithSanctions(Account account, DateTime now)
    {
        IReadOnlyList<Sanction> accountSanctions = _unitOfWork.Sanctions.ListAccountSanctions(account.AccountId);
        IReadOnlyList<Sanction> sanctionsInEffect = [.. accountSanctions.Where(sanction => sanction.IsInEffectAt(now))];
        if (account.AccountStatus == AccountStatus.Suspended && sanctionsInEffect.Count == 0)
        {
            LiftSuspension(account, accountSanctions, now);
        }

        if (account.AccountStatus == AccountStatus.Active && sanctionsInEffect.Count > 0)
        {
            RestoreSanctionedStatus(account, sanctionsInEffect);
        }
    }

    private static void RestoreSanctionedStatus(Account account, IReadOnlyList<Sanction> sanctionsInEffect)
    {
        Sanction strongestSanction = sanctionsInEffect
            .OrderByDescending(sanction => sanction.IsPermanent())
            .First();
        account.ApplySanction(strongestSanction);
        _logger.Warn($"An active account had a sanction in effect. AccountId={account.AccountId}");
    }

    private void LiftSuspension(Account account, IReadOnlyList<Sanction> accountSanctions, DateTime now)
    {
        account.LiftSuspension();
        IEnumerable<string> endedSanctions = accountSanctions
            .OrderByDescending(sanction => sanction.EndsAt)
            .Take(1)
            .Select(sanction => FormattableString.Invariant(
                $"SanctionId={sanction.SanctionId}; EndedAt={sanction.EndsAt:yyyy-MM-dd HH:mm:ss}"));
        string detail = string.Concat(endedSanctions);
        var logEntry = new ModerationLogEntry(ModerationAction.SuspensionLifted, account.AccountId, detail, now);
        _unitOfWork.ModerationLogs.Add(logEntry);
        _logger.Info($"Suspension lifted at login. AccountId={account.AccountId}; {detail}");
    }

    private AccountRestrictedException RestrictByAccountStatus(Account account, AccessAttempt attempt)
    {
        AccountRestriction restriction = _restrictionsByStatus.GetValueOrDefault(account.AccountStatus, NoRestriction);
        if (restriction == NoRestriction)
        {
            throw new InvalidOperationException($"Unsupported account status. AccountStatus={account.AccountStatus}");
        }

        AccessLogResult result = restriction == AccountRestriction.Pending
            ? AccessLogResult.AccountPending
            : AccessLogResult.AccountSanctioned;
        RecordAccessLog(result, attempt, account.AccountId);
        if (restriction == AccountRestriction.Suspended)
        {
            return RestrictSuspendedAccount(account.AccountId, attempt.OccurredAt);
        }

        return new AccountRestrictedException(restriction);
    }

    private AccountRestrictedException RestrictSuspendedAccount(int accountId, DateTime now)
    {
        IReadOnlyList<Sanction> accountSanctions = _unitOfWork.Sanctions.ListAccountSanctions(accountId);
        DateTime? suspendedUntil = accountSanctions
            .Where(sanction => sanction.IsInEffectAt(now))
            .Max(sanction => sanction.EndsAt);
        return AccountRestrictedException.ForSuspension(suspendedUntil);
    }

    private LoggedInPlayer AdmitActiveAccount(Account account, AccessAttempt attempt)
    {
        if (account.IsTwoFactorEnabled)
        {
            Func<PendingVerification> startVerification = () => StartVerification(account, attempt.OccurredAt);
            PendingVerification pendingVerification = _unitOfWork.RunInTransaction(startVerification);
            throw new TwoFactorRequiredException(pendingVerification);
        }

        return OpenSession(account, attempt, AccessLogResult.LoginSucceeded);
    }

    private PendingVerification StartVerification(Account account, DateTime now)
    {
        LockUnchangedAccount(account, now);
        return _twoFactorVerifier.Start(account, now);
    }

    private LoggedInPlayer OpenSession(Account account, AccessAttempt attempt, AccessLogResult result)
    {
        Func<LoggedInPlayer> addSession = () => AddSession(account, attempt, result);
        return _unitOfWork.RunInTransaction(addSession);
    }

    private LoggedInPlayer AddSession(Account account, AccessAttempt attempt, AccessLogResult result)
    {
        LockUnchangedAccount(account, attempt.OccurredAt);
        GeneratedToken token = _tokenGenerator.Generate();
        var session = new Session(account.AccountId, token.TokenHash, attempt.OccurredAt, attempt.Connection);
        _unitOfWork.Sessions.Add(session);
        RecordAccessLog(result, attempt, account.AccountId);
        return new LoggedInPlayer(token.Token, account.Nickname, account.PreferredLanguage);
    }

    private void LockUnchangedAccount(Account account, DateTime now)
    {
        bool hadTwoFactor = account.IsTwoFactorEnabled;
        _unitOfWork.Accounts.LockForUpdate(account.AccountId);
        _unitOfWork.SaveChanges();
        PasswordLock.Acquire(account, _unitOfWork);
        bool isStillAdmitted = account.AccountStatus == AccountStatus.Active
            && account.IsTwoFactorEnabled == hadTwoFactor
            && !account.IsLockedAt(now)
            && !HasSanctionInEffect(account.AccountId, now);
        if (!isStillAdmitted)
        {
            throw new ConcurrentChangeException("The account changed while the login was being checked.");
        }
    }

    private bool HasSanctionInEffect(int accountId, DateTime now)
    {
        IReadOnlyList<Sanction> accountSanctions = _unitOfWork.Sanctions.ListAccountSanctions(accountId);
        return accountSanctions.Any(sanction => sanction.IsInEffectAt(now));
    }

    private void RecordAccessLog(AccessLogResult result, AccessAttempt attempt, int? accountId)
    {
        var accessLog = new AccessLog(result, attempt, accountId);
        _unitOfWork.AccessLogs.Add(accessLog);
        _unitOfWork.SaveChanges();
        string message = $"Login attempt processed. Result={result}; AccountId={accountId}";
        bool isLoginSucceeded = result == AccessLogResult.LoginSucceeded || result == AccessLogResult.LoginSucceededByEmail;
        if (isLoginSucceeded)
        {
            _logger.Info(message);
            return;
        }

        _logger.Warn(message);
    }
}
