using System;
using Bastion.Contracts.Accounts.Settings;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Accounts.Languages;
using Bastion.Server.Application.Accounts.Passwords;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Common;
using Bastion.Server.Host.Sessions;
using CoreWCF;
using log4net;

namespace Bastion.Server.Host.Accounts;

/// <inheritdoc/>
[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, ConcurrencyMode = ConcurrencyMode.Multiple)]
public sealed class AccountSettingsService : IAccountSettingsService
{
    private const string ServerFailureReason = "The server could not change the account.";

    private static readonly ILog _logger = LogManager.GetLogger(typeof(AccountSettingsService));

    private readonly IPasswordChangeService _passwordChangeService;
    private readonly IPreferredLanguageService _preferredLanguageService;
    private readonly ILogoutService _logoutService;
    private readonly IConcurrentChangeRetry _changeRetry;
    private readonly TimeProvider _timeProvider;

    public AccountSettingsService(
        IPasswordChangeService passwordChangeService,
        IPreferredLanguageService preferredLanguageService,
        ILogoutService logoutService,
        IConcurrentChangeRetry changeRetry,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(passwordChangeService);
        ArgumentNullException.ThrowIfNull(preferredLanguageService);
        ArgumentNullException.ThrowIfNull(logoutService);
        ArgumentNullException.ThrowIfNull(changeRetry);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _passwordChangeService = passwordChangeService;
        _preferredLanguageService = preferredLanguageService;
        _logoutService = logoutService;
        _changeRetry = changeRetry;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public int ChangePassword(string? sessionToken, PasswordChangeForm? form)
    {
        SessionAttempt attempt = CreateSessionAttempt(sessionToken);
        PasswordChange change = AccountSettingsTranslator.RequireChange(form);
        Func<int> changePassword = () => _passwordChangeService.ChangePassword(attempt, change);
        try
        {
            return RunWithRetry(nameof(ChangePassword), changePassword);
        }
        catch (InvalidSessionException ex)
        {
            throw SessionTranslator.ToFault(ex);
        }
        catch (PasswordChangeRejectedException ex)
        {
            throw AccountSettingsTranslator.ToFault(ex);
        }
        catch (AccountRestrictedException ex)
        {
            throw LoginTranslator.ToFault(ex);
        }
    }

    /// <inheritdoc/>
    public void ChangePreferredLanguage(string? sessionToken, string? languageCode)
    {
        SessionAttempt attempt = CreateSessionAttempt(sessionToken);
        string code = AccountSettingsTranslator.RequireLanguageCode(languageCode);
        Action changeLanguage = () => _preferredLanguageService.ChangePreferredLanguage(attempt, code);
        Func<bool> completeChange = () => CompleteOperation(changeLanguage);
        try
        {
            RunWithRetry(nameof(ChangePreferredLanguage), completeChange);
        }
        catch (InvalidSessionException ex)
        {
            throw SessionTranslator.ToFault(ex);
        }
        catch (UnsupportedLanguageException ex)
        {
            throw AccountSettingsTranslator.ToFault(ex);
        }
    }

    /// <inheritdoc/>
    public void LogOut(string? sessionToken)
    {
        SessionAttempt attempt = CreateSessionAttempt(sessionToken);
        try
        {
            _logoutService.LogOut(attempt);
        }
        catch (InvalidSessionException ex)
        {
            throw SessionTranslator.ToFault(ex);
        }
    }

    private TResult RunWithRetry<TResult>(string operationName, Func<TResult> operation)
    {
        try
        {
            return _changeRetry.Run(operation);
        }
        catch (ConcurrentChangeException ex)
        {
            _logger.Error($"Another request changed the same rows twice. Operation={operationName}", ex);
            throw new FaultException(ServerFailureReason);
        }
    }

    private static bool CompleteOperation(Action operation)
    {
        operation();
        return true;
    }

    private SessionAttempt CreateSessionAttempt(string? sessionToken)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        string ipAddress = CallerAddress.GetCurrent();
        DateTime now = _timeProvider.GetUtcNow().UtcDateTime;
        return SessionTranslator.ToSessionAttempt(token, ipAddress, now);
    }
}
