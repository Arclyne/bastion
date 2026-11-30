using System;
using System.Collections.Generic;
using Bastion.Contracts.Friends;
using Bastion.Contracts.Leaderboards;
using Bastion.Contracts.Profiles;
using Bastion.Domain.GameModes;
using Bastion.Server.Application.Profiles;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Common;
using Bastion.Server.Host.Friends;
using CoreWCF;

namespace Bastion.Server.Host.Profiles;

public static class ProfileTranslator
{
    private const ProfileRejectionReason NoReason = (ProfileRejectionReason)(-1);
    private const LeaderboardGameMode NoLeaderboardGameMode = (LeaderboardGameMode)(-1);

    private static readonly IReadOnlyDictionary<ProfileRejection, ProfileRejectionReason> _reasonsByRejection =
        new Dictionary<ProfileRejection, ProfileRejectionReason>
        {
            [ProfileRejection.GuestAccount] = ProfileRejectionReason.GuestAccount,
            [ProfileRejection.UnknownIcon] = ProfileRejectionReason.UnknownIcon,
            [ProfileRejection.TooManyLinks] = ProfileRejectionReason.TooManyLinks,
            [ProfileRejection.InvalidLinks] = ProfileRejectionReason.InvalidLinks,
            [ProfileRejection.PlayerNotFound] = ProfileRejectionReason.PlayerNotFound,
        };

    private static readonly IReadOnlyDictionary<GameModeCode, LeaderboardGameMode> _leaderboardModesByCode =
        new Dictionary<GameModeCode, LeaderboardGameMode>
        {
            [GameModeCode.Classic] = LeaderboardGameMode.Classic,
            [GameModeCode.FourPlayers] = LeaderboardGameMode.FourPlayers,
            [GameModeCode.Quick] = LeaderboardGameMode.Quick,
        };

    public static EditableProfile RequireProfile(ProfileContent? profile)
    {
        if (profile is null)
        {
            var missingProfile = new ProfileRejectedException(ProfileRejection.InvalidLinks, []);
            throw ToFault(missingProfile);
        }

        string[] links = profile.Links ?? [];
        return new EditableProfile(profile.IconId, links);
    }

    public static ProfileContent ToProfileContent(EditableProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        string[] links = ContractArray.ConvertAll(profile.Links, CopyLink);
        var content = new ProfileContent
        {
            IconId = profile.IconId,
            Links = links,
        };
        return content;
    }

    public static string RequireNickname(string? nickname)
    {
        if (nickname is null)
        {
            var missingNickname = new ProfileRejectedException(ProfileRejection.PlayerNotFound, []);
            throw ToFault(missingNickname);
        }

        return nickname;
    }

    public static PlayerProfileCard ToProfileCard(PlayerProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        string[] links = ContractArray.ConvertAll(profile.Showcase.Links, CopyLink);
        ProfileModeRecord[] modeRecords = ContractArray.ConvertAll(profile.Showcase.ModeRecords, ToProfileModeRecord);
        PlayerRelationship relationship = FriendshipTranslator.ToRelationship(profile.Relationship);
        var card = new PlayerProfileCard
        {
            Nickname = profile.Owner.Nickname,
            IconId = profile.Owner.IconId,
            IsGuest = profile.Owner.IsGuest,
            Links = links,
            ModeRecords = modeRecords,
            Relationship = relationship,
        };
        return card;
    }

    public static FaultException<ProfileRejectedFault> ToFault(ProfileRejectedException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        ProfileRejectionReason reason = ToReason(rejection.Rejection);
        int[] rejectedLinkPositions = ContractArray.ConvertAll(rejection.RejectedLinkPositions, CopyPosition);
        var fault = new ProfileRejectedFault
        {
            Reason = reason,
            RejectedLinkPositions = rejectedLinkPositions,
        };
        return FaultExceptionFactory.Create(fault, rejection);
    }

    public static FaultException<ProfileRejectedFault> ToFault(GuestAccountException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        var guestRejection = new ProfileRejectedException(ProfileRejection.GuestAccount, []);
        return ToFault(guestRejection);
    }

    private static string CopyLink(string link)
    {
        return link;
    }

    private static int CopyPosition(int position)
    {
        return position;
    }

    private static ProfileModeRecord ToProfileModeRecord(ModeRecord modeRecord)
    {
        LeaderboardGameMode gameMode = ToLeaderboardGameMode(modeRecord.GameModeCode);
        return new ProfileModeRecord
        {
            GameMode = gameMode,
            EloRating = modeRecord.Statistic.EloRating,
            MatchesPlayed = modeRecord.Statistic.MatchesPlayed,
            MatchesWon = modeRecord.Statistic.MatchesWon,
            MatchesLost = modeRecord.Statistic.MatchesLost,
        };
    }

    private static LeaderboardGameMode ToLeaderboardGameMode(GameModeCode code)
    {
        LeaderboardGameMode gameMode = _leaderboardModesByCode.GetValueOrDefault(code, NoLeaderboardGameMode);
        if (gameMode == NoLeaderboardGameMode)
        {
            throw new ArgumentOutOfRangeException(nameof(code), code, "Unsupported game mode.");
        }

        return gameMode;
    }

    private static ProfileRejectionReason ToReason(ProfileRejection rejection)
    {
        ProfileRejectionReason reason = _reasonsByRejection.GetValueOrDefault(rejection, NoReason);
        if (reason == NoReason)
        {
            throw new ArgumentOutOfRangeException(nameof(rejection), rejection, "Unsupported profile rejection.");
        }

        return reason;
    }
}
