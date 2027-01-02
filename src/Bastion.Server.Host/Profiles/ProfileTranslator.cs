using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Contracts.Friends;
using Bastion.Contracts.Profiles;
using Bastion.Domain.Matches.HeadToHead;
using Bastion.Server.Application.Profiles;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Common;
using Bastion.Server.Host.Friends;
using Bastion.Server.Host.Leaderboards;
using Bastion.Server.Host.Matches;
using CoreWCF;

namespace Bastion.Server.Host.Profiles;

public static class ProfileTranslator
{
    private const ProfileRejectionReason NoReason = (ProfileRejectionReason)(-1);

    private static readonly IReadOnlyDictionary<ProfileRejection, ProfileRejectionReason> _reasonsByRejection =
        new Dictionary<ProfileRejection, ProfileRejectionReason>
        {
            [ProfileRejection.GuestAccount] = ProfileRejectionReason.GuestAccount,
            [ProfileRejection.UnknownIcon] = ProfileRejectionReason.UnknownIcon,
            [ProfileRejection.TooManyLinks] = ProfileRejectionReason.TooManyLinks,
            [ProfileRejection.InvalidLinks] = ProfileRejectionReason.InvalidLinks,
            [ProfileRejection.PlayerNotFound] = ProfileRejectionReason.PlayerNotFound,
            [ProfileRejection.InvalidPhoto] = ProfileRejectionReason.InvalidPhoto,
            [ProfileRejection.NoPhoto] = ProfileRejectionReason.NoPhoto,
        };

    public static EditableProfile RequireProfile(ProfileContent? profile)
    {
        if (profile is null)
        {
            var missingProfile = new ProfileRejectedException(ProfileRejection.InvalidLinks, []);
            throw ToFault(missingProfile);
        }

        IEnumerable<string> links = (profile.Links ?? []).Select(ReadLink);
        return new EditableProfile(profile.IconId, [.. links]);
    }

    private static string ReadLink(string? link)
    {
        return link ?? string.Empty;
    }

    public static ProfileContent ToProfileContent(EditableProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        string[] links = ContractArray.ConvertAll(profile.Links, CopyLink);
        var content = new ProfileContent
        {
            IconId = profile.IconId,
            Links = links,
            PhotoId = profile.PhotoId,
        };
        return content;
    }

    public static byte[] RequirePhoto(byte[]? photo)
    {
        if (photo is null)
        {
            var missingPhoto = new ProfileRejectedException(ProfileRejection.InvalidPhoto, []);
            throw ToFault(missingPhoto);
        }

        return photo;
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
        HeadToHeadScore score = profile.SharedRecord.Score;
        SharedMatchEntry[] sharedMatches = ContractArray.ConvertAll(
            profile.SharedRecord.RecentMatches,
            ToSharedMatchEntry);
        var card = new PlayerProfileCard
        {
            Nickname = profile.Owner.Nickname,
            IconId = profile.Owner.IconId,
            PhotoId = profile.Owner.PhotoId,
            IsGuest = profile.Owner.IsGuest,
            Links = links,
            ModeRecords = modeRecords,
            Relationship = relationship,
            FriendCode = profile.Owner.FriendCode,
            ViewerWins = score.FirstPlayerWins,
            ShownPlayerWins = score.SecondPlayerWins,
            Draws = score.Draws,
            SharedMatches = sharedMatches,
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
        var gameMode = LeaderboardTranslator.ToLeaderboardGameMode(modeRecord.GameModeCode);
        return new ProfileModeRecord
        {
            GameMode = gameMode,
            EloRating = modeRecord.Statistic.EloRating,
            MatchesPlayed = modeRecord.Statistic.MatchesPlayed,
            MatchesWon = modeRecord.Statistic.MatchesWon,
            MatchesLost = modeRecord.Statistic.MatchesLost,
        };
    }

    private static SharedMatchEntry ToSharedMatchEntry(SharedMatchSummary summary)
    {
        return new SharedMatchEntry
        {
            GameMode = LeaderboardTranslator.ToLeaderboardGameMode(summary.GameModeCode),
            EndReason = MatchTranslator.ToContractEndReason(summary.EndReason),
            EndedAt = summary.EndedAt,
            Result = ToHeadToHeadResult(summary.Outcome),
        };
    }

    private static HeadToHeadResult ToHeadToHeadResult(HeadToHeadOutcome outcome)
    {
        return outcome switch
        {
            HeadToHeadOutcome.FirstPlayerWon => HeadToHeadResult.ViewerWon,
            HeadToHeadOutcome.SecondPlayerWon => HeadToHeadResult.ShownPlayerWon,
            HeadToHeadOutcome.Draw => HeadToHeadResult.Draw,
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Unsupported head-to-head outcome."),
        };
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
