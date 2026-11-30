using System;
using System.Collections.Generic;
using System.ServiceModel;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.Ranking;
using Bastion.Contracts.Profiles;

namespace Bastion.Client.Networking.Profiles;

public static class ProfileContractTranslator
{
    private const ProfileRejection NoRejection = (ProfileRejection)(-1);

    private static readonly IReadOnlyDictionary<ProfileRejectionReason, ProfileRejection> _rejectionsByReason =
        new Dictionary<ProfileRejectionReason, ProfileRejection>
        {
            [ProfileRejectionReason.GuestAccount] = ProfileRejection.GuestAccount,
            [ProfileRejectionReason.UnknownIcon] = ProfileRejection.UnknownIcon,
            [ProfileRejectionReason.TooManyLinks] = ProfileRejection.TooManyLinks,
            [ProfileRejectionReason.InvalidLinks] = ProfileRejection.InvalidLinks,
            [ProfileRejectionReason.PlayerNotFound] = ProfileRejection.PlayerNotFound,
            [ProfileRejectionReason.InvalidPhoto] = ProfileRejection.InvalidPhoto,
            [ProfileRejectionReason.NoPhoto] = ProfileRejection.NoPhoto,
        };

    public static Exception ToServiceCallException(Exception cause)
    {
        ArgumentNullException.ThrowIfNull(cause);

        if (cause is FaultException<ProfileRejectedFault> rejected)
        {
            return ToRejectedException(rejected);
        }

        return ServiceFailureTranslator.ToServiceCallException(cause);
    }

    public static EditableProfile ToEditableProfile(ProfileContent content)
    {
        ArgumentNullException.ThrowIfNull(content);

        string[] links = content.Links ?? Array.Empty<string>();
        string photoId = content.PhotoId ?? string.Empty;
        return new EditableProfile(content.IconId, links)
        {
            PhotoId = photoId,
        };
    }

    public static ProfileContent ToProfileContent(EditableProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        string[] links = [.. profile.Links];
        var content = new ProfileContent
        {
            IconId = profile.IconId,
            Links = links,
        };
        return content;
    }

    public static PlayerProfile ToPlayerProfile(PlayerProfileCard card)
    {
        ArgumentNullException.ThrowIfNull(card);

        string nickname = card.Nickname ?? string.Empty;
        string photoId = card.PhotoId ?? string.Empty;
        var owner = new ProfileOwner(nickname, card.IconId, card.IsGuest)
        {
            PhotoId = photoId,
        };
        string[] links = card.Links ?? Array.Empty<string>();
        ProfileModeRecord[] modeRecordEntries = card.ModeRecords ?? Array.Empty<ProfileModeRecord>();
        ModeRecord[] modeRecords = Array.ConvertAll(modeRecordEntries, ToModeRecord);
        var showcase = new ProfileShowcase(links, modeRecords);
        FriendRelationship relationship = FriendContractTranslator.ToRelationship(card.Relationship);
        return new PlayerProfile(owner, showcase, relationship);
    }

    private static ModeRecord ToModeRecord(ProfileModeRecord entry)
    {
        var gameMode = LeaderboardContractTranslator.ToRankingGameMode(entry.GameMode);
        var matches = new MatchTally(entry.MatchesPlayed, entry.MatchesWon, entry.MatchesLost);
        return new ModeRecord(gameMode, entry.EloRating, matches);
    }

    private static ProfileRejectedException ToRejectedException(FaultException<ProfileRejectedFault> rejected)
    {
        ProfileRejectedFault fault = rejected.Detail;
        ProfileRejection rejection = _rejectionsByReason.GetValueOrDefault(fault.Reason, NoRejection);
        if (rejection == NoRejection)
        {
            throw new ArgumentOutOfRangeException(nameof(rejected), fault.Reason, "Unsupported profile rejection.");
        }

        int[] rejectedLinkPositions = fault.RejectedLinkPositions ?? Array.Empty<int>();
        return new ProfileRejectedException(rejection, rejectedLinkPositions, rejected);
    }
}
