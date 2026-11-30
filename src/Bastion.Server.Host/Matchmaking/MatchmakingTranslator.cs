using System;
using Bastion.Contracts.Matchmaking;
using Bastion.Contracts.Notifications;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matchmaking;
using Bastion.Server.Application.Matchmaking;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Common;
using CoreWCF;

namespace Bastion.Server.Host.Matchmaking;

public static class MatchmakingTranslator
{
    public static FaultException<SearchRejectedFault> ToFault(SearchRejectedException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        var fault = new SearchRejectedFault
        {
            Reason = ToRejectionReason(rejection.Rejection),
        };
        return FaultExceptionFactory.Create(fault, rejection);
    }

    public static FaultException<SearchRejectedFault> ToFault(GuestAccountException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        var fault = new SearchRejectedFault
        {
            Reason = SearchRejectionReason.GuestAccount,
        };
        return FaultExceptionFactory.Create(fault, rejection);
    }

    public static SearchChoice ToSearchChoice(SearchOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        GameModeCode gameModeCode = ToGameModeCode(options.GameMode);
        return new SearchChoice(gameModeCode, options.ClockMinutes);
    }

    public static MatchFoundNotification ToMatchFoundNotification(CreatedMatch createdMatch, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(createdMatch);

        MatchFoundParticipant[] participants = ContractArray.ConvertAll(
            createdMatch.Participants,
            ToMatchFoundParticipant);
        return new MatchFoundNotification
        {
            OccurredAt = now,
            MatchId = createdMatch.MatchId,
            BoardSize = createdMatch.Format.GameMode.BoardSize,
            WallsPerPlayer = createdMatch.Format.WallsPerPlayer,
            ClockMinutes = createdMatch.Format.ClockMinutes,
            Participants = participants,
        };
    }

    public static PresenceRequestedNotification ToPresenceRequestedNotification(PresenceRequest request, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(request);

        return new PresenceRequestedNotification
        {
            OccurredAt = now,
            Deadline = request.Deadline,
        };
    }

    public static SearchEndedNotification ToSearchEndedNotification(SearchEndReason reason, DateTime now)
    {
        SearchEndedReason searchEndedReason = ToSearchEndedReason(reason);
        return new SearchEndedNotification
        {
            OccurredAt = now,
            Reason = searchEndedReason,
        };
    }

    private static SearchRejectionReason ToRejectionReason(SearchRejection rejection)
    {
        switch (rejection)
        {
            case SearchRejection.NotificationsUnavailable:
                return SearchRejectionReason.NotificationsUnavailable;
            case SearchRejection.UnfinishedMatch:
                return SearchRejectionReason.UnfinishedMatch;
            case SearchRejection.InRoom:
                return SearchRejectionReason.InRoom;
            case SearchRejection.InvalidChoice:
                return SearchRejectionReason.InvalidOptions;
            default:
                throw new ArgumentOutOfRangeException(nameof(rejection), rejection, "Unsupported search rejection.");
        }
    }

    private static GameModeCode ToGameModeCode(SearchGameMode gameMode)
    {
        switch (gameMode)
        {
            case SearchGameMode.Classic:
                return GameModeCode.Classic;
            case SearchGameMode.FourPlayers:
                return GameModeCode.FourPlayers;
            case SearchGameMode.Quick:
                return GameModeCode.Quick;
            default:
                throw new ArgumentOutOfRangeException(nameof(gameMode), gameMode, "Unsupported search game mode.");
        }
    }

    private static MatchFoundParticipant ToMatchFoundParticipant(CreatedMatchParticipant participant)
    {
        return new MatchFoundParticipant
        {
            Nickname = participant.Player.Nickname,
            EloRating = participant.EloRating,
            TurnOrder = participant.TurnOrder,
        };
    }

    private static SearchEndedReason ToSearchEndedReason(SearchEndReason reason)
    {
        switch (reason)
        {
            case SearchEndReason.Cancelled:
                return SearchEndedReason.Cancelled;
            case SearchEndReason.PresenceExpired:
                return SearchEndedReason.PresenceExpired;
            case SearchEndReason.MatchCreationFailed:
                return SearchEndedReason.MatchCreationFailed;
            default:
                throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unsupported search end reason.");
        }
    }
}
