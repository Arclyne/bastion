using System;
using System.Security.Cryptography;
using Bastion.Contracts.Accounts;
using Bastion.Contracts.Accounts.TwoFactor;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Accounts.TwoFactor;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Common;
using Bastion.Server.Host.Sessions;
using CoreWCF;
using log4net;

namespace Bastion.Server.Host.Accounts;

/// <inheritdoc/>
[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, ConcurrencyMode = ConcurrencyMode.Multiple)]
public sealed class TwoFactorService : ITwoFactorService
{
    private const string ServerFailureReason = "The server could not change the second factor.";

    private static readonly ILog _logger = LogManager.GetLogger(typeof(TwoFactorService));

    private readonly ITwoFactorSettingsService _twoFactorSettingsService;
    private readonly IConcurrentChangeRetry _changeRetry;
    private readonly TimeProvider _timeProvider;

    public TwoFactorService(
        ITwoFactorSettingsService twoFactorSettingsService,
        IConcurrentChangeRetry changeRetry,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(twoFactorSettingsService);
        ArgumentNullException.ThrowIfNull(changeRetry);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _twoFactorSettingsService = twoFactorSettingsService;
        _changeRetry = changeRetry;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public bool IsTwoFactorEnabled(string? sessionToken)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        Func<bool> isTwoFactorEnabled = () => _twoFactorSettingsService.IsTwoFactorEnabled(token, GetUtcNow());
        return TranslateTwoFactorFailures(nameof(IsTwoFactorEnabled), isTwoFactorEnabled);
    }

    /// <inheritdoc/>
    public TwoFactorSetup StartEnablingTwoFactor(string? sessionToken, string? password)
    {
        SessionAttempt attempt = CreateSessionAttempt(sessionToken);
        string typedPassword = password ?? string.Empty;
        Func<AuthenticatorSetup> startEnabling =
            () => _twoFactorSettingsService.StartEnablingTwoFactor(attempt, typedPassword);
        AuthenticatorSetup setup = TranslateTwoFactorFailures(nameof(StartEnablingTwoFactor), startEnabling);
        return TwoFactorTranslator.ToSetup(setup);
    }

    /// <inheritdoc/>
    public void CompleteEnablingTwoFactor(string? sessionToken, AuthenticatorAnswer? answer)
    {
        SessionAttempt attempt = CreateSessionAttempt(sessionToken);
        VerificationAnswer verificationAnswer = TwoFactorTranslator.RequireAnswer(answer);
        Action completeEnabling =
            () => _twoFactorSettingsService.CompleteEnablingTwoFactor(attempt, verificationAnswer);
        TranslateTwoFactorFailures(nameof(CompleteEnablingTwoFactor), completeEnabling);
    }

    /// <inheritdoc/>
    public void AbandonEnablingTwoFactor(string? sessionToken, string? verificationToken)
    {
        string abandonedToken = verificationToken ?? string.Empty;
        Action<SessionAttempt> abandonEnabling =
            attempt => _twoFactorSettingsService.AbandonEnablingTwoFactor(attempt, abandonedToken);
        LogOneWayFailures(nameof(AbandonEnablingTwoFactor), sessionToken, abandonEnabling);
    }

    /// <inheritdoc/>
    public IssuedVerification StartDisablingTwoFactor(string? sessionToken, string? password)
    {
        SessionAttempt attempt = CreateSessionAttempt(sessionToken);
        string typedPassword = password ?? string.Empty;
        Func<PendingVerification> startDisabling =
            () => _twoFactorSettingsService.StartDisablingTwoFactor(attempt, typedPassword);
        PendingVerification pendingVerification =
            TranslateTwoFactorFailures(nameof(StartDisablingTwoFactor), startDisabling);
        return TwoFactorTranslator.ToIssuedVerification(pendingVerification);
    }

    /// <inheritdoc/>
    public void CompleteDisablingTwoFactor(string? sessionToken, AuthenticatorAnswer? answer)
    {
        SessionAttempt attempt = CreateSessionAttempt(sessionToken);
        VerificationAnswer verificationAnswer = TwoFactorTranslator.RequireAnswer(answer);
        Action completeDisabling =
            () => _twoFactorSettingsService.CompleteDisablingTwoFactor(attempt, verificationAnswer);
        TranslateTwoFactorFailures(nameof(CompleteDisablingTwoFactor), completeDisabling);
    }

    /// <inheritdoc/>
    public void SendRemovalEmailCode(string? sessionToken, string? verificationToken)
    {
        SessionAttempt attempt = CreateSessionAttempt(sessionToken);
        string token = TwoFactorTranslator.RequireVerificationToken(verificationToken);
        Action sendRemovalEmailCode = () => _twoFactorSettingsService.SendRemovalEmailCode(attempt, token);
        TranslateTwoFactorFailures(nameof(SendRemovalEmailCode), sendRemovalEmailCode);
    }

    /// <inheritdoc/>
    public void CompleteDisablingWithEmailCode(string? sessionToken, EmailCodeAnswer? answer)
    {
        SessionAttempt attempt = CreateSessionAttempt(sessionToken);
        VerificationAnswer verificationAnswer = TwoFactorTranslator.RequireEmailAnswer(answer);
        Action completeDisabling =
            () => _twoFactorSettingsService.CompleteDisablingWithEmailCode(attempt, verificationAnswer);
        TranslateTwoFactorFailures(nameof(CompleteDisablingWithEmailCode), completeDisabling);
    }

    /// <inheritdoc/>
    public void AbandonDisablingTwoFactor(string? sessionToken, string? verificationToken)
    {
        string abandonedToken = verificationToken ?? string.Empty;
        Action<SessionAttempt> abandonDisabling =
            attempt => _twoFactorSettingsService.AbandonDisablingTwoFactor(attempt, abandonedToken);
        LogOneWayFailures(nameof(AbandonDisablingTwoFactor), sessionToken, abandonDisabling);
    }

    private TResult TranslateTwoFactorFailures<TResult>(string operationName, Func<TResult> operation)
    {
        try
        {
            return _changeRetry.Run(operation);
        }
        catch (InvalidSessionException ex)
        {
            throw SessionTranslator.ToFault(ex);
        }
        catch (GuestAccountException ex)
        {
            throw TwoFactorTranslator.ToFault(ex);
        }
        catch (InvalidVerificationException ex)
        {
            throw TwoFactorTranslator.ToFault(ex);
        }
        catch (TwoFactorRejectedException ex)
        {
            throw TwoFactorTranslator.ToFault(ex);
        }
        catch (TwoFactorCodeRejectedException ex)
        {
            throw TwoFactorTranslator.ToFault(ex);
        }
        catch (EmailCodeNotSentException ex)
        {
            throw TwoFactorTranslator.ToFault(ex);
        }
        catch (AccountRestrictedException ex)
        {
            throw LoginTranslator.ToFault(ex);
        }
        catch (ConcurrentChangeException ex)
        {
            _logger.Error($"Another request changed the same rows twice. Operation={operationName}", ex);
            throw new FaultException(ServerFailureReason);
        }
        catch (CryptographicException ex)
        {
            _logger.Error($"The second-factor key could not be read. Operation={operationName}", ex);
            throw new FaultException(ServerFailureReason);
        }
    }

    private SessionAttempt CreateSessionAttempt(string? sessionToken)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        string ipAddress = CallerAddress.GetCurrent();
        DateTime now = GetUtcNow();
        return SessionTranslator.ToSessionAttempt(token, ipAddress, now);
    }

    private void TranslateTwoFactorFailures(string operationName, Action operation)
    {
        Func<bool> completeOperation = () => CompleteOperation(operation);
        TranslateTwoFactorFailures(operationName, completeOperation);
    }

    private static bool CompleteOperation(Action operation)
    {
        operation();
        return true;
    }

    private void LogOneWayFailures(string operationName, string? sessionToken, Action<SessionAttempt> operation)
    {
        if (sessionToken is null)
        {
            _logger.Warn($"A one-way second-factor request arrived without a session. Operation={operationName}");
            return;
        }

        try
        {
            string ipAddress = CallerAddress.GetCurrent();
            DateTime now = GetUtcNow();
            var attempt = SessionTranslator.ToSessionAttempt(sessionToken, ipAddress, now);
            Action runOperation = () => operation(attempt);
            Func<bool> completeOperation = () => CompleteOperation(runOperation);
            _changeRetry.Run(completeOperation);
        }
        catch (InvalidSessionException ex)
        {
            _logger.Warn(
                $"A one-way second-factor request was ignored because the session is not valid. Operation={operationName}",
                ex);
        }
        catch (GuestAccountException ex)
        {
            _logger.Warn($"A one-way second-factor request from a guest was ignored. Operation={operationName}", ex);
        }
        catch (ConcurrentChangeException ex)
        {
            _logger.Warn($"A one-way second-factor request clashed twice with another one. Operation={operationName}", ex);
        }
    }

    private DateTime GetUtcNow()
    {
        return _timeProvider.GetUtcNow().UtcDateTime;
    }
}
