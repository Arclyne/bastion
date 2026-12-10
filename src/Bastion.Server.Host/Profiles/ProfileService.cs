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

namespace Bastion.Server.Host.Profiles;

/// <inheritdoc/>
[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, ConcurrencyMode = ConcurrencyMode.Multiple)]
public sealed class ProfileService : IProfileService
{
    private const string ServerFailureReason = "The server could not read or save the profile.";
    private const string IncidentIdFormat = "N";

    private static readonly ILog _logger = LogManager.GetLogger(typeof(ProfileService));

    private readonly IProfilePhotoService _profilePhotoService;
    private readonly IProfileEditService _profileEditService;
    private readonly IProfileQueryService _profileQueryService;
    private readonly TimeProvider _timeProvider;

    public ProfileService(
        IProfilePhotoService profilePhotoService,
        IProfileEditService profileEditService,
        IProfileQueryService profileQueryService,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(profilePhotoService);
        ArgumentNullException.ThrowIfNull(profileEditService);
        ArgumentNullException.ThrowIfNull(profileQueryService);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _profilePhotoService = profilePhotoService;
        _profileEditService = profileEditService;
        _profileQueryService = profileQueryService;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public ProfileContent GetEditableProfile(string? sessionToken)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        Func<ProfileContent> getEditableProfile = () => GetEditableProfileThroughApplication(token);
        return TranslateProfileFailures(nameof(GetEditableProfile), getEditableProfile);
    }

    /// <inheritdoc/>
    public ProfileContent SaveProfile(string? sessionToken, ProfileContent? profile)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        EditableProfile editableProfile = ProfileTranslator.RequireProfile(profile);
        string ipAddress = CallerAddress.GetCurrent();
        var attempt = SessionTranslator.ToSessionAttempt(token, ipAddress, GetUtcNow());
        Func<ProfileContent> saveProfile = () => SaveProfileThroughApplication(attempt, editableProfile);
        return TranslateProfileFailures(nameof(SaveProfile), saveProfile);
    }

    /// <inheritdoc/>
    public PlayerProfileCard GetProfile(string? sessionToken, string? nickname)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        string shownNickname = ProfileTranslator.RequireNickname(nickname);
        Func<PlayerProfileCard> getProfile = () => GetProfileThroughApplication(token, shownNickname);
        return TranslateProfileFailures(nameof(GetProfile), getProfile);
    }

    /// <inheritdoc/>
    public string UploadPhoto(string? sessionToken, byte[]? photo)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        byte[] uploadedPhoto = ProfileTranslator.RequirePhoto(photo);
        string ipAddress = CallerAddress.GetCurrent();
        var attempt = SessionTranslator.ToSessionAttempt(token, ipAddress, GetUtcNow());
        Func<string> uploadPhoto = () => _profilePhotoService.UploadPhoto(attempt, uploadedPhoto);
        return TranslateProfileFailures(nameof(UploadPhoto), uploadPhoto);
    }

    /// <inheritdoc/>
    public void RemovePhoto(string? sessionToken)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        Action removePhoto = () => _profilePhotoService.RemovePhoto(token, GetUtcNow());
        TranslateProfileFailures(nameof(RemovePhoto), removePhoto);
    }

    /// <inheritdoc/>
    public byte[] GetPhoto(string? sessionToken, string? nickname)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        string shownNickname = ProfileTranslator.RequireNickname(nickname);
        Func<byte[]> getPhoto = () => _profilePhotoService.GetPhoto(token, shownNickname, GetUtcNow());
        return TranslateProfileFailures(nameof(GetPhoto), getPhoto);
    }

    private ProfileContent GetEditableProfileThroughApplication(string token)
    {
        EditableProfile profile = _profileEditService.GetEditableProfile(token, GetUtcNow());
        return ProfileTranslator.ToProfileContent(profile);
    }

    private ProfileContent SaveProfileThroughApplication(SessionAttempt attempt, EditableProfile profile)
    {
        EditableProfile savedProfile = _profileEditService.SaveProfile(attempt, profile);
        return ProfileTranslator.ToProfileContent(savedProfile);
    }

    private PlayerProfileCard GetProfileThroughApplication(string token, string nickname)
    {
        PlayerProfile profile = _profileQueryService.GetProfile(token, nickname, GetUtcNow());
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
        catch (ProfilePhotoFolderException ex)
        {
            throw ReportServerFailure(operationName, ex);
        }
    }

    private static void TranslateProfileFailures(string operationName, Action operation)
    {
        Func<bool> completeOperation = () => CompleteOperation(operation);
        TranslateProfileFailures(operationName, completeOperation);
    }

    private static bool CompleteOperation(Action operation)
    {
        operation();
        return true;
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
