using System;
using System.Data.Common;
using Bastion.Contracts.Profiles;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Profiles;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Common;
using Bastion.Server.Host.Sessions;
using CoreWCF;
using log4net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Bastion.Server.Host.Profiles;

/// <inheritdoc/>
[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, ConcurrencyMode = ConcurrencyMode.Multiple)]
public sealed class ProfileService : IProfileService
{
    private const string ServerFailureReason = "The server could not read or save the profile.";
    private const string IncidentIdFormat = "N";

    private static readonly ILog _logger = LogManager.GetLogger(typeof(ProfileService));

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _timeProvider;

    public ProfileService(IServiceScopeFactory scopeFactory, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(scopeFactory);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _scopeFactory = scopeFactory;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public ProfileContent GetEditableProfile(string? sessionToken)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        Func<ProfileContent> getEditableProfile = () => GetEditableProfileInRequestScope(token);
        return TranslateProfileFailures(nameof(GetEditableProfile), getEditableProfile);
    }

    /// <inheritdoc/>
    public ProfileContent SaveProfile(string? sessionToken, ProfileContent? profile)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        EditableProfile editableProfile = ProfileTranslator.RequireProfile(profile);
        string ipAddress = CallerAddress.GetCurrent();
        var attempt = SessionTranslator.ToSessionAttempt(token, ipAddress, GetUtcNow());
        Func<ProfileContent> saveProfile = () => SaveProfileInRequestScope(attempt, editableProfile);
        return TranslateProfileFailures(nameof(SaveProfile), saveProfile);
    }

    /// <inheritdoc/>
    public PlayerProfileCard GetProfile(string? sessionToken, string? nickname)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        string shownNickname = ProfileTranslator.RequireNickname(nickname);
        Func<PlayerProfileCard> getProfile = () => GetProfileInRequestScope(token, shownNickname);
        return TranslateProfileFailures(nameof(GetProfile), getProfile);
    }

    private ProfileContent GetEditableProfileInRequestScope(string token)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        IProfileEditService profileEdit = scope.ServiceProvider.GetRequiredService<IProfileEditService>();
        EditableProfile profile = profileEdit.GetEditableProfile(token, GetUtcNow());
        return ProfileTranslator.ToProfileContent(profile);
    }

    private ProfileContent SaveProfileInRequestScope(SessionAttempt attempt, EditableProfile profile)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        IProfileEditService profileEdit = scope.ServiceProvider.GetRequiredService<IProfileEditService>();
        EditableProfile savedProfile = profileEdit.SaveProfile(attempt, profile);
        return ProfileTranslator.ToProfileContent(savedProfile);
    }

    private PlayerProfileCard GetProfileInRequestScope(string token, string nickname)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        IProfileQueryService profileQuery = scope.ServiceProvider.GetRequiredService<IProfileQueryService>();
        PlayerProfile profile = profileQuery.GetProfile(token, nickname, GetUtcNow());
        return ProfileTranslator.ToProfileCard(profile);
    }

    private static TResult TranslateProfileFailures<TResult>(string operationName, Func<TResult> operation)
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
            throw ProfileTranslator.ToFault(ex);
        }
        catch (ProfileRejectedException ex)
        {
            throw ProfileTranslator.ToFault(ex);
        }
        catch (DbUpdateException ex)
        {
            throw ReportServerFailure(operationName, ex);
        }
        catch (DbException ex)
        {
            throw ReportServerFailure(operationName, ex);
        }
    }

    private static FaultException ReportServerFailure(string operationName, Exception cause)
    {
        var incidentGuid = Guid.NewGuid();
        string incidentId = incidentGuid.ToString(IncidentIdFormat);
        _logger.Error(
            $"The profile could not be read or saved. Operation={operationName}; IncidentId={incidentId}",
            cause);
        string reason = $"{ServerFailureReason} IncidentId={incidentId}";
        return new FaultException(reason);
    }

    private DateTime GetUtcNow()
    {
        return _timeProvider.GetUtcNow().UtcDateTime;
    }
}
