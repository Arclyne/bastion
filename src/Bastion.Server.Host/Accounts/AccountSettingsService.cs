using System;
using System.Data.Common;
using Bastion.Contracts.Accounts;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Common;
using Bastion.Server.Host.Sessions;
using CoreWCF;
using log4net;
using Microsoft.EntityFrameworkCore;

namespace Bastion.Server.Host.Accounts;

/// <inheritdoc/>
[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, ConcurrencyMode = ConcurrencyMode.Multiple)]
public sealed class AccountSettingsService : IAccountSettingsService
{
    private const string PasswordFailureReason = "The server could not change the password.";
    private const string LogoutFailureReason = "The server could not close the session.";

    private static readonly ILog _logger = LogManager.GetLogger(typeof(AccountSettingsService));

    private readonly IPasswordChangeService _passwordChangeService;
    private readonly ILogoutService _logoutService;
    private readonly TimeProvider _timeProvider;

    public AccountSettingsService(
        IPasswordChangeService passwordChangeService,
        ILogoutService logoutService,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(passwordChangeService);
        ArgumentNullException.ThrowIfNull(logoutService);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _passwordChangeService = passwordChangeService;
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
        catch (DbUpdateException ex)
        {
            throw LogServerFailure(nameof(ChangePassword), PasswordFailureReason, ex);
        }
        catch (DbException ex)
        {
            throw LogServerFailure(nameof(ChangePassword), PasswordFailureReason, ex);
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
        catch (DbUpdateException ex)
        {
            throw LogServerFailure(nameof(LogOut), LogoutFailureReason, ex);
        }
        catch (DbException ex)
        {
            throw LogServerFailure(nameof(LogOut), LogoutFailureReason, ex);
        }
    }

    private SessionAttempt CreateSessionAttempt(string? sessionToken)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        string ipAddress = CallerAddress.GetCurrent();
        DateTime now = _timeProvider.GetUtcNow().UtcDateTime;
        return SessionTranslator.ToSessionAttempt(token, ipAddress, now);
    }

    private static FaultException LogServerFailure(string operationName, string failureReason, Exception exception)
    {
        string incidentId = Guid.NewGuid().ToString("N");
        _logger.Error(
            $"An account setting could not be saved. Operation={operationName}; IncidentId={incidentId}",
            exception);
        return new FaultException($"{failureReason} IncidentId={incidentId}");
    }
}
