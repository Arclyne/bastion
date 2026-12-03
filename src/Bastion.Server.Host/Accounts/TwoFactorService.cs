using System;
using System.Data.Common;
using System.Security.Cryptography;
using Bastion.Contracts.Accounts;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Common;
using Bastion.Server.Host.Sessions;
using CoreWCF;
using log4net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Bastion.Server.Host.Accounts;

/// <inheritdoc/>
[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, ConcurrencyMode = ConcurrencyMode.Multiple)]
public sealed class TwoFactorService : ITwoFactorService
{
    private const string ServerFailureReason = "The server could not change the second factor.";

    private static readonly ILog _logger = LogManager.GetLogger(typeof(TwoFactorService));

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _timeProvider;

    public TwoFactorService(IServiceScopeFactory scopeFactory, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(scopeFactory);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _scopeFactory = scopeFactory;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public bool IsTwoFactorEnabled(string? sessionToken)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        Func<bool> isTwoFactorEnabled = () => IsTwoFactorEnabledInRequestScope(token);
        return TranslateTwoFactorFailures(nameof(IsTwoFactorEnabled), isTwoFactorEnabled);
    }

    /// <inheritdoc/>
    public TwoFactorSetup StartEnablingTwoFactor(string? sessionToken, string? password)
    {
        SessionAttempt attempt = CreateSessionAttempt(sessionToken);
        string typedPassword = password ?? string.Empty;
        Func<TwoFactorSetup> startEnabling = () => StartEnablingInRequestScope(attempt, typedPassword);
        return TranslateTwoFactorFailures(nameof(StartEnablingTwoFactor), startEnabling);
    }

    /// <inheritdoc/>
    public void CompleteEnablingTwoFactor(string? sessionToken, AuthenticatorAnswer? answer)
    {
        SessionAttempt attempt = CreateSessionAttempt(sessionToken);
        VerificationAnswer verificationAnswer = TwoFactorTranslator.RequireAnswer(answer);
        Action completeEnabling = () => CompleteEnablingInRequestScope(attempt, verificationAnswer);
        TranslateTwoFactorFailures(nameof(CompleteEnablingTwoFactor), completeEnabling);
    }

    /// <inheritdoc/>
    public void AbandonEnablingTwoFactor(string? sessionToken, string? verificationToken)
    {
        string abandonedToken = verificationToken ?? string.Empty;
        Action<SessionAttempt> abandonEnabling = attempt => AbandonEnablingInRequestScope(attempt, abandonedToken);
        LogOneWayFailures(nameof(AbandonEnablingTwoFactor), sessionToken, abandonEnabling);
    }

    /// <inheritdoc/>
    public IssuedVerification StartDisablingTwoFactor(string? sessionToken, string? password)
    {
        SessionAttempt attempt = CreateSessionAttempt(sessionToken);
        string typedPassword = password ?? string.Empty;
        Func<IssuedVerification> startDisabling = () => StartDisablingInRequestScope(attempt, typedPassword);
        return TranslateTwoFactorFailures(nameof(StartDisablingTwoFactor), startDisabling);
    }

    /// <inheritdoc/>
    public void CompleteDisablingTwoFactor(string? sessionToken, AuthenticatorAnswer? answer)
    {
        SessionAttempt attempt = CreateSessionAttempt(sessionToken);
        VerificationAnswer verificationAnswer = TwoFactorTranslator.RequireAnswer(answer);
        Action completeDisabling = () => CompleteDisablingInRequestScope(attempt, verificationAnswer);
        TranslateTwoFactorFailures(nameof(CompleteDisablingTwoFactor), completeDisabling);
    }

    /// <inheritdoc/>
    public void AbandonDisablingTwoFactor(string? sessionToken, string? verificationToken)
    {
        string abandonedToken = verificationToken ?? string.Empty;
        Action<SessionAttempt> abandonDisabling = attempt => AbandonDisablingInRequestScope(attempt, abandonedToken);
        LogOneWayFailures(nameof(AbandonDisablingTwoFactor), sessionToken, abandonDisabling);
    }

    private bool IsTwoFactorEnabledInRequestScope(string token)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        ITwoFactorSettingsService settings = scope.ServiceProvider.GetRequiredService<ITwoFactorSettingsService>();
        DateTime now = GetUtcNow();
        return settings.IsTwoFactorEnabled(token, now);
    }

    private static TResult TranslateTwoFactorFailures<TResult>(string operationName, Func<TResult> operation)
    {
        try
        {
            return operation();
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
        catch (AuthenticatorCodeRejectedException ex)
        {
            throw TwoFactorTranslator.ToFault(ex);
        }
        catch (AccountRestrictedException ex)
        {
            throw LoginTranslator.ToFault(ex);
        }
        catch (CryptographicException ex)
        {
            _logger.Error($"The second-factor key could not be read. Operation={operationName}", ex);
            throw new FaultException(ServerFailureReason);
        }
        catch (DbUpdateException ex)
        {
            _logger.Error($"The second-factor change could not be saved. Operation={operationName}", ex);
            throw new FaultException(ServerFailureReason);
        }
        catch (DbException ex)
        {
            _logger.Error($"A database command failed. Operation={operationName}", ex);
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

    private TwoFactorSetup StartEnablingInRequestScope(SessionAttempt attempt, string password)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        ITwoFactorSettingsService settings = scope.ServiceProvider.GetRequiredService<ITwoFactorSettingsService>();
        AuthenticatorSetup setup = settings.StartEnablingTwoFactor(attempt, password);
        return TwoFactorTranslator.ToSetup(setup);
    }

    private void CompleteEnablingInRequestScope(SessionAttempt attempt, VerificationAnswer answer)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        ITwoFactorSettingsService settings = scope.ServiceProvider.GetRequiredService<ITwoFactorSettingsService>();
        settings.CompleteEnablingTwoFactor(attempt, answer);
    }

    private static void TranslateTwoFactorFailures(string operationName, Action operation)
    {
        Func<bool> completeOperation = () => CompleteOperation(operation);
        TranslateTwoFactorFailures(operationName, completeOperation);
    }

    private static bool CompleteOperation(Action operation)
    {
        operation();
        return true;
    }

    private void AbandonEnablingInRequestScope(SessionAttempt attempt, string verificationToken)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        ITwoFactorSettingsService settings = scope.ServiceProvider.GetRequiredService<ITwoFactorSettingsService>();
        settings.AbandonEnablingTwoFactor(attempt, verificationToken);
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
            operation(attempt);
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
        catch (DbUpdateException ex)
        {
            _logger.Error($"The cancelled second-factor change could not be saved. Operation={operationName}", ex);
        }
        catch (DbException ex)
        {
            _logger.Error($"A database command failed during a one-way second-factor request. Operation={operationName}", ex);
        }
    }

    private IssuedVerification StartDisablingInRequestScope(SessionAttempt attempt, string password)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        ITwoFactorSettingsService settings = scope.ServiceProvider.GetRequiredService<ITwoFactorSettingsService>();
        PendingVerification pendingVerification = settings.StartDisablingTwoFactor(attempt, password);
        return TwoFactorTranslator.ToIssuedVerification(pendingVerification);
    }

    private void CompleteDisablingInRequestScope(SessionAttempt attempt, VerificationAnswer answer)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        ITwoFactorSettingsService settings = scope.ServiceProvider.GetRequiredService<ITwoFactorSettingsService>();
        settings.CompleteDisablingTwoFactor(attempt, answer);
    }

    private void AbandonDisablingInRequestScope(SessionAttempt attempt, string verificationToken)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        ITwoFactorSettingsService settings = scope.ServiceProvider.GetRequiredService<ITwoFactorSettingsService>();
        settings.AbandonDisablingTwoFactor(attempt, verificationToken);
    }

    private DateTime GetUtcNow()
    {
        return _timeProvider.GetUtcNow().UtcDateTime;
    }
}
