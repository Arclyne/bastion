using System;
using Bastion.Contracts.Matches;
using Bastion.Contracts.Notifications.Matches;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Matches.Closure;
using Bastion.Server.Application.Matches.Draws;
using Bastion.Server.Application.Matches.Moves;
using Bastion.Server.Host.Common;
using CoreWCF;
using DomainAbandonmentPreview = Bastion.Domain.Matches.AbandonmentPreview;
using DomainDrawOfferRejectionReason = Bastion.Domain.Matches.Draws.DrawOfferRejectionReason;
using DomainMatchEndReason = Bastion.Domain.Matches.MatchEndReason;
using DomainParticipationResult = Bastion.Domain.Matches.ParticipationResult;
using DomainWallOrientation = Bastion.Domain.Matches.Walls.WallOrientation;
using DomainWallRejectionReason = Bastion.Domain.Matches.Walls.WallRejectionReason;

namespace Bastion.Server.Host.Matches;

public static class MatchTranslator
{
    public static FaultException<MatchNotJoinedFault> ToFault(MatchNotJoinedException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        var fault = new MatchNotJoinedFault();
        return FaultExceptionFactory.Create(fault, rejection);
    }

    public static FaultException<NotYourTurnFault> ToFault(NotYourTurnException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        var fault = new NotYourTurnFault
        {
            CurrentTurnOrder = rejection.CurrentTurnOrder,
            NextMoveNumber = rejection.NextMoveNumber,
        };
        return FaultExceptionFactory.Create(fault, rejection);
    }

    public static FaultException<IllegalMoveFault> ToFault(IllegalMoveException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        var fault = new IllegalMoveFault();
        return FaultExceptionFactory.Create(fault, rejection);
    }

    public static FaultException<IllegalWallFault> ToFault(IllegalWallException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        WallRejectionReason reason = ToContractReason(rejection.Reason);
        var fault = new IllegalWallFault
        {
            Reason = reason,
            BlockedTurnOrder = rejection.BlockedTurnOrder,
        };
        return FaultExceptionFactory.Create(fault, rejection);
    }

    public static FaultException<DrawOfferRejectedFault> ToFault(DrawOfferRejectedException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        DrawOfferRejectionReason reason = ToContractReason(rejection.Reason);
        var fault = new DrawOfferRejectedFault
        {
            Reason = reason,
            MovesLeft = rejection.MovesLeft,
        };
        return FaultExceptionFactory.Create(fault, rejection);
    }

    public static FaultException<DrawNotPendingFault> ToFault(DrawNotPendingException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        var fault = new DrawNotPendingFault();
        return FaultExceptionFactory.Create(fault, rejection);
    }

    public static FaultException<IllegalWallFault> CreateUnreadableWallFault()
    {
        var rejection = new IllegalWallException(DomainWallRejectionReason.OutOfBoard, blockedTurnOrder: null);
        return ToFault(rejection);
    }

    public static ChosenPawnMove ToChosenPawnMove(PawnMove pawnMove)
    {
        ArgumentNullException.ThrowIfNull(pawnMove);

        string destinationSquare = pawnMove.ToSquare ?? string.Empty;
        return new ChosenPawnMove(pawnMove.MatchId, pawnMove.MoveNumber, destinationSquare);
    }

    public static ChosenWall ToChosenWall(WallPlacement wall)
    {
        ArgumentNullException.ThrowIfNull(wall);

        string groove = wall.Groove ?? string.Empty;
        DomainWallOrientation orientation = ToDomainOrientation(wall.Orientation);
        return new ChosenWall
        {
            MatchId = wall.MatchId,
            MoveNumber = wall.MoveNumber,
            Groove = groove,
            Orientation = orientation,
        };
    }

    public static PawnMovedNotification ToPawnMovedNotification(int matchId, PawnMoveNotice notice, DateTime occurredAt)
    {
        ArgumentNullException.ThrowIfNull(notice);

        return new PawnMovedNotification
        {
            MatchId = matchId,
            MoverNickname = notice.MoverNickname,
            FromSquare = notice.FromSquare,
            ToSquare = notice.ToSquare,
            NextTurnOrder = notice.NextTurnOrder,
            NextMoveNumber = notice.NextMoveNumber,
            RemainingClockMilliseconds = notice.RemainingClockMilliseconds,
            OccurredAt = occurredAt,
        };
    }

    public static WallPlacedNotification ToWallPlacedNotification(
        int matchId,
        WallPlacementNotice notice,
        DateTime occurredAt)
    {
        ArgumentNullException.ThrowIfNull(notice);

        WallOrientation orientation = ToContractOrientation(notice.Orientation);
        return new WallPlacedNotification
        {
            MatchId = matchId,
            PlacerNickname = notice.PlacerNickname,
            Groove = notice.Groove,
            Orientation = orientation,
            RemainingWalls = notice.RemainingWalls,
            NextTurnOrder = notice.NextTurnOrder,
            NextMoveNumber = notice.NextMoveNumber,
            RemainingClockMilliseconds = notice.RemainingClockMilliseconds,
            OccurredAt = occurredAt,
        };
    }

    public static AbandonmentPreview ToContractPreview(DomainAbandonmentPreview preview)
    {
        ArgumentNullException.ThrowIfNull(preview);

        return new AbandonmentPreview
        {
            IsRanked = preview.IsRanked,
            InitialElo = preview.InitialElo,
            FinalElo = preview.FinalElo,
            Placement = preview.Placement,
            ActivePlayerCount = preview.ActivePlayerCount,
        };
    }

    public static MatchEndedNotification ToMatchEndedNotification(
        int matchId,
        MatchEndNotice notice,
        DateTime occurredAt)
    {
        ArgumentNullException.ThrowIfNull(notice);

        MatchEndReason endReason = ToContractEndReason(notice.EndReason);
        MatchStanding[] standings = ContractArray.ConvertAll(notice.Standings, ToMatchStanding);
        return new MatchEndedNotification
        {
            MatchId = matchId,
            EndReason = endReason,
            DecidingTurnOrder = notice.DecidingTurnOrder,
            IsRanked = notice.IsRanked,
            MoveCount = notice.MoveCount,
            PlayedSeconds = notice.PlayedSeconds,
            Standings = standings,
            OccurredAt = occurredAt,
        };
    }

    public static ParticipationEndedNotification ToParticipationEndedNotification(
        int matchId,
        ParticipationEndNotice notice,
        DateTime occurredAt)
    {
        ArgumentNullException.ThrowIfNull(notice);

        MatchEndReason endReason = ToContractEndReason(notice.EndReason);
        MatchStanding[] standings = ContractArray.ConvertAll(notice.Standings, ToMatchStanding);
        return new ParticipationEndedNotification
        {
            MatchId = matchId,
            EndReason = endReason,
            DepartingTurnOrder = notice.DepartingTurnOrder,
            ActivePlayerCount = notice.ActivePlayerCount,
            IsRanked = notice.IsRanked,
            NextTurnOrder = notice.NextTurnOrder,
            NextMoveNumber = notice.NextMoveNumber,
            MoveCount = notice.MoveCount,
            PlayedSeconds = notice.PlayedSeconds,
            Standings = standings,
            OccurredAt = occurredAt,
        };
    }

    public static MatchEndReason ToContractEndReason(DomainMatchEndReason endReason)
    {
        return endReason switch
        {
            DomainMatchEndReason.Goal => MatchEndReason.Goal,
            DomainMatchEndReason.Timeout => MatchEndReason.Timeout,
            DomainMatchEndReason.Resignation => MatchEndReason.Resignation,
            DomainMatchEndReason.Draw => MatchEndReason.Draw,
            DomainMatchEndReason.Abandonment => MatchEndReason.Abandonment,
            DomainMatchEndReason.Disconnection => MatchEndReason.Disconnection,
            _ => throw new ArgumentOutOfRangeException(nameof(endReason), endReason, "Unsupported match end reason."),
        };
    }

    public static ParticipationResult ToContractResult(DomainParticipationResult result)
    {
        return result switch
        {
            DomainParticipationResult.Won => ParticipationResult.Won,
            DomainParticipationResult.Lost => ParticipationResult.Lost,
            DomainParticipationResult.Draw => ParticipationResult.Draw,
            _ => throw new ArgumentOutOfRangeException(nameof(result), result, "Unsupported participation result."),
        };
    }

    private static DrawOfferRejectionReason ToContractReason(DomainDrawOfferRejectionReason reason)
    {
        return reason switch
        {
            DomainDrawOfferRejectionReason.NotTwoPlayers => DrawOfferRejectionReason.NotTwoPlayers,
            DomainDrawOfferRejectionReason.AlreadyOffered => DrawOfferRejectionReason.AlreadyOffered,
            DomainDrawOfferRejectionReason.TooSoon => DrawOfferRejectionReason.TooSoon,
            _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unsupported draw offer rejection."),
        };
    }

    private static WallRejectionReason ToContractReason(DomainWallRejectionReason reason)
    {
        return reason switch
        {
            DomainWallRejectionReason.NoWallsLeft => WallRejectionReason.NoWallsLeft,
            DomainWallRejectionReason.OutOfBoard => WallRejectionReason.OutOfBoard,
            DomainWallRejectionReason.GrooveTaken => WallRejectionReason.GrooveTaken,
            DomainWallRejectionReason.WouldBlockPlayer => WallRejectionReason.WouldBlockPlayer,
            _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unsupported wall rejection reason."),
        };
    }

    private static DomainWallOrientation ToDomainOrientation(WallOrientation orientation)
    {
        return orientation switch
        {
            WallOrientation.Horizontal => DomainWallOrientation.Horizontal,
            WallOrientation.Vertical => DomainWallOrientation.Vertical,
            _ => throw new ArgumentOutOfRangeException(
                                nameof(orientation),
                                orientation,
                                "Unsupported wall orientation."),
        };
    }

    public static WallOrientation ToContractOrientation(DomainWallOrientation orientation)
    {
        return orientation switch
        {
            DomainWallOrientation.Horizontal => WallOrientation.Horizontal,
            DomainWallOrientation.Vertical => WallOrientation.Vertical,
            _ => throw new ArgumentOutOfRangeException(
                                nameof(orientation),
                                orientation,
                                "Unsupported wall orientation."),
        };
    }

    private static MatchStanding ToMatchStanding(PlayerStanding standing)
    {
        var matchStanding = new MatchStanding
        {
            TurnOrder = standing.TurnOrder,
            Placement = standing.Placement,
            InitialElo = standing.InitialElo,
            FinalElo = standing.FinalElo,
            RemainingWalls = standing.RemainingWalls,
        };
        if (standing.Result is not null)
        {
            matchStanding.Result = ToContractResult(standing.Result.Value);
        }

        if (standing.EndReason is not null)
        {
            matchStanding.EndReason = ToContractEndReason(standing.EndReason.Value);
        }

        return matchStanding;
    }
}
