using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Accounts;
using Bastion.Domain.Common;
using Bastion.Domain.GameModes;
using Bastion.Domain.Statistics;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Friends;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Application.Profiles;

/// <inheritdoc/>
public sealed class ProfileQueryService : IProfileQueryService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ISessionVerifier _sessionVerifier;

    public ProfileQueryService(IUnitOfWork unitOfWork, ISessionVerifier sessionVerifier)
    {
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(sessionVerifier);

        _unitOfWork = unitOfWork;
        _sessionVerifier = sessionVerifier;
    }

    /// <inheritdoc/>
    public PlayerProfile GetProfile(string sessionToken, string nickname, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(nickname);

        PlayerIdentity viewer = _sessionVerifier.VerifyRegisteredIdentity(sessionToken, now);
        Account shownAccount = FindShownAccount(nickname);
        var relationshipResolver = FriendRelationshipResolver.Load(_unitOfWork, viewer.AccountId, now);
        FriendRelationship relationship = relationshipResolver.Resolve(shownAccount.AccountId);
        bool isGuest = shownAccount.AccountType == AccountType.Guest;
        var owner = new ProfileOwner(shownAccount.Nickname, shownAccount.IconId, isGuest)
        {
            PhotoId = ProfilePhotoReader.ReadPhotoId(shownAccount),
        };
        ProfileShowcase showcase = ReadShowcase(shownAccount.AccountId, isGuest);
        return new PlayerProfile(owner, showcase, relationship);
    }

    private static ModeRecord CreateModeRecord(
        GameMode gameMode,
        IReadOnlyList<ModeStatistic> savedStatistics,
        int accountId)
    {
        ModeStatistic? savedStatistic = savedStatistics.FirstOrDefault(
            statistic => statistic.GameModeId == gameMode.GameModeId);
        ModeStatistic statistic = savedStatistic ?? ModeStatistic.StartFor(accountId, gameMode.GameModeId);
        return new ModeRecord(gameMode.Code, statistic);
    }

    private Account FindShownAccount(string nickname)
    {
        Lookup<Account> foundAccount = _unitOfWork.Accounts.FindByNickname(nickname);
        if (!foundAccount.IsFound || foundAccount.GetValue().AccountStatus != AccountStatus.Active)
        {
            throw new ProfileRejectedException(ProfileRejection.PlayerNotFound, []);
        }

        return foundAccount.GetValue();
    }

    private ProfileShowcase ReadShowcase(int accountId, bool isGuest)
    {
        if (isGuest)
        {
            return new ProfileShowcase([], []);
        }

        IReadOnlyList<string> links = ProfileLinkReader.ListAddresses(_unitOfWork.SocialLinks, accountId);
        IReadOnlyList<ModeRecord> modeRecords = ListModeRecords(accountId);
        return new ProfileShowcase(links, modeRecords);
    }

    private IReadOnlyList<ModeRecord> ListModeRecords(int accountId)
    {
        IReadOnlyList<ModeStatistic> savedStatistics = _unitOfWork.ModeStatistics.ListByAccount(accountId);
        IReadOnlyList<GameMode> activeGameModes = _unitOfWork.GameModes.ListActiveGameModes();
        IEnumerable<ModeRecord> modeRecords = activeGameModes
            .Select(gameMode => CreateModeRecord(gameMode, savedStatistics, accountId));
        return [.. modeRecords];
    }
}
