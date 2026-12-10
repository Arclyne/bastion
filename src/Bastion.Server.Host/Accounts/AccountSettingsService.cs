using System;
using Bastion.Contracts.Accounts.Settings;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Accounts.Languages;
using Bastion.Server.Application.Accounts.Passwords;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Common;
using Bastion.Server.Host.Sessions;
using CoreWCF;

namespace Bastion.Server.Host.Accounts;

/// <inheritdoc/>
[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, ConcurrencyMode = ConcurrencyMode.Multiple)]
public sealed class AccountSettingsService : IAccountSettingsService
{
    private readonly IPasswordChangeService _passwordChangeService;
    private readonly IPreferredLanguageService _preferredLanguageService;
    private readonly ILogoutService _logoutService;
    private readonly TimeProvider _timeProvider;

    public AccountSettingsService(
        IPasswordChangeService passwordChangeService,
        IPreferredLanguageService preferredLanguageService,
        ILogoutService logoutService,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(passwordChangeService);
        ArgumentNullException.ThrowIfNull(preferredLanguageService);
        ArgumentNullException.ThrowIfNull(logoutService);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _passwordChangeService = passwordChangeService;
        _preferredLanguageService = preferredLanguageService;
        _logoutService = logoutService;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public int ChangePassword(string? sessionToken, PasswordChangeForm? form)
    {
        SessionAttempt attempt = CreateSessionAttempt(sessionToken);
        PasswordChange change = AccountSettingsTranslator.RequireChange(form);
        try
        {
            return _passwordChangeService.ChangePassword(attempt, change);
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
        try
        {
            _preferredLanguageService.ChangePreferredLanguage(attempt, code);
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

    private SessionAttempt CreateSessionAttempt(string? sessionToken)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        string ipAddress = CallerAddress.GetCurrent();
        DateTime now = _timeProvider.GetUtcNow().UtcDateTime;
        return SessionTranslator.ToSessionAttempt(token, ipAddress, now);
    }
}
