using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Accounts;
using Bastion.Domain.Common;
using Bastion.Domain.Profiles;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Sessions;
using log4net;

namespace Bastion.Server.Application.Profiles;

/// <inheritdoc/>
public sealed class ProfileEditService : IProfileEditService
{
    private const int FirstLinkIndex = 0;
    private const int NoRejectedLinks = 0;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(ProfileEditService));

    private readonly IUnitOfWork _unitOfWork;
    private readonly ISessionVerifier _sessionVerifier;

    public ProfileEditService(IUnitOfWork unitOfWork, ISessionVerifier sessionVerifier)
    {
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(sessionVerifier);

        _unitOfWork = unitOfWork;
        _sessionVerifier = sessionVerifier;
    }

    /// <inheritdoc/>
    public EditableProfile GetEditableProfile(string sessionToken, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        PlayerIdentity player = _sessionVerifier.VerifyRegisteredIdentity(sessionToken, now);
        Account account = FindAccount(player.AccountId);
        return ReadProfile(account);
    }

    /// <inheritdoc/>
    public EditableProfile SaveProfile(SessionAttempt attempt, EditableProfile profile)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(profile);

        PlayerIdentity player = _sessionVerifier.VerifyRegisteredIdentity(attempt.SessionToken, attempt.OccurredAt);
        RequireValidProfile(profile, attempt.Connection, player.AccountId);
        Account account = FindAccount(player.AccountId);
        Func<EditableProfile> saveProfile = () => SaveValidProfile(account, profile);
        EditableProfile savedProfile = _unitOfWork.RunInTransaction(saveProfile);
        _logger.Info($"Profile saved. AccountId={account.AccountId}; LinkCount={profile.Links.Count}");
        return savedProfile;
    }

    private Account FindAccount(int accountId)
    {
        Lookup<Account> foundAccount = _unitOfWork.Accounts.FindById(accountId);
        return foundAccount.GetValue();
    }

    private EditableProfile ReadProfile(Account account)
    {
        IReadOnlyList<string> links = _unitOfWork.SocialLinks.ListUrlsByAccount(account.AccountId);
        return new EditableProfile(account.IconId, links)
        {
            PhotoId = account.PhotoId,
        };
    }

    private static void RequireValidProfile(EditableProfile profile, ClientConnection connection, int accountId)
    {
        if (!ProfilePolicy.IsPredefinedIcon(profile.IconId))
        {
            ReportDiscrepancy(ProfileRejection.UnknownIcon, connection, accountId);
            throw new ProfileRejectedException(ProfileRejection.UnknownIcon, []);
        }

        if (profile.Links.Count > ProfilePolicy.MaximumLinkCount)
        {
            ReportDiscrepancy(ProfileRejection.TooManyLinks, connection, accountId);
            throw new ProfileRejectedException(ProfileRejection.TooManyLinks, []);
        }

        IReadOnlyList<int> rejectedPositions = ListRejectedPositions(profile.Links);
        if (rejectedPositions.Count > NoRejectedLinks)
        {
            ReportDiscrepancy(ProfileRejection.InvalidLinks, connection, accountId);
            throw new ProfileRejectedException(ProfileRejection.InvalidLinks, rejectedPositions);
        }
    }

    private static void ReportDiscrepancy(ProfileRejection rejection, ClientConnection connection, int accountId)
    {
        _logger.Warn(
            $"A profile that the client should have rejected reached the server. AccountId={accountId}; " +
            $"Rejection={rejection}; ClientVersion={connection.ClientVersion}; IpAddress={connection.IpAddress}");
    }

    private static IReadOnlyList<int> ListRejectedPositions(IReadOnlyList<string> links)
    {
        IEnumerable<int> rejectedPositions = Enumerable.Range(FirstLinkIndex, links.Count)
            .Where(index => ProfilePolicy.FindLinkDefect(links[index]).IsFound)
            .Select(ToLinkPosition);
        return [.. rejectedPositions];
    }

    private static int ToLinkPosition(int linkIndex)
    {
        return linkIndex + ProfilePolicy.FirstLinkPosition;
    }

    private EditableProfile SaveValidProfile(Account account, EditableProfile profile)
    {
        _unitOfWork.Accounts.LockAndReload(account);
        account.ChangeIcon(profile.IconId);
        _unitOfWork.SocialLinks.RemoveAll(account.AccountId);
        for (int index = FirstLinkIndex; index < profile.Links.Count; index++)
        {
            int linkPosition = ToLinkPosition(index);
            byte position = (byte)linkPosition;
            var link = new SocialLink(account.AccountId, position, profile.Links[index]);
            _unitOfWork.SocialLinks.Add(link);
        }

        _unitOfWork.SaveChanges();
        return ReadProfile(account);
    }
}
