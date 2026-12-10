using System;
using Bastion.Contracts.Matchmaking;
using Bastion.Contracts.Notifications.Matchmaking;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matchmaking;
using Bastion.Server.Application.Matchmaking;
using Bastion.Server.Application.Matchmaking.Creation;
using Bastion.Server.Application.Matchmaking.Pool;
using Bastion.Server.Application.Matchmaking.Search;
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
        return rejection switch
        {
            SearchRejection.NotificationsUnavailable => SearchRejectionReason.NotificationsUnavailable,
            SearchRejection.UnfinishedMatch => SearchRejectionReason.UnfinishedMatch,
            SearchRejection.InRoom => SearchRejectionReason.InRoom,
            SearchRejection.InvalidChoice => SearchRejectionReason.InvalidOptions,
            _ => throw new ArgumentOutOfRangeException(nameof(rejection), rejection, "Unsupported search rejection."),
        };
    }

    private static GameModeCode ToGameModeCode(SearchGameMode gameMode)
    {
        return gameMode switch
        {
            SearchGameMode.Classic => GameModeCode.Classic,
            SearchGameMode.FourPlayers => GameModeCode.FourPlayers,
            SearchGameMode.Quick => GameModeCode.Quick,
            _ => throw new ArgumentOutOfRangeException(nameof(gameMode), gameMode, "Unsupported search game mode."),
        };
    }

    private static MatchFoundParticipant ToMatchFoundParticipant(CreatedMatchParticipant participant)
    {
        return new MatchFoundParticipant
        {
            Nickname = participant.Player.Nickname,
            EloRating = participant.EloRating,
            TurnOrder = participant.TurnOrder,
            IconId = participant.Player.Avatar.IconId,
            PhotoId = participant.Player.Avatar.PhotoId,
        };
    }

    private static SearchEndedReason ToSearchEndedReason(SearchEndReason reason)
    {
        return reason switch
        {
            SearchEndReason.Cancelled => SearchEndedReason.Cancelled,
            SearchEndReason.PresenceExpired => SearchEndedReason.PresenceExpired,
            SearchEndReason.MatchCreationFailed => SearchEndedReason.MatchCreationFailed,
            _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unsupported search end reason."),
        };
    }
}
