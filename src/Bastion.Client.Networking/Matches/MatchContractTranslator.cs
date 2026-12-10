using System;
using System.Collections.Generic;
using System.Linq;
using System.ServiceModel;
using Bastion.Client.Networking.Matches.Closure;
using Bastion.Client.Networking.Matches.Draws;
using Bastion.Client.Networking.Matches.Moves;
using Bastion.Client.Networking.Notifications.Matches;
using Bastion.Contracts.Matches;
using Bastion.Contracts.Notifications.Matches;

namespace Bastion.Client.Networking.Matches;

public static class MatchContractTranslator
{
    public static PawnMove ToPawnMove(ChosenPawnMove chosenMove)
    {
        ArgumentNullException.ThrowIfNull(chosenMove);

        return new PawnMove
        {
            MatchId = chosenMove.MatchId,
            MoveNumber = chosenMove.MoveNumber,
            ToSquare = chosenMove.ToSquare,
        };
    }

    public static WallPlacement ToWallPlacement(ChosenWall wall)
    {
        ArgumentNullException.ThrowIfNull(wall);

        WallOrientation orientation = ToContractOrientation(wall.Orientation);
        return new WallPlacement
        {
            MatchId = wall.MatchId,
            MoveNumber = wall.MoveNumber,
            Groove = wall.Groove,
            Orientation = orientation,
        };
    }

    public static IllegalWallException ToIllegalWallException(FaultException<IllegalWallFault> fault)
    {
        ArgumentNullException.ThrowIfNull(fault);

        WallPlacementRejection rejection = ToRejection(fault.Detail.Reason);
        return new IllegalWallException(rejection, fault.Detail.BlockedTurnOrder, fault);
    }

    public static DrawOfferRejectedException ToDrawOfferRejectedException(FaultException<DrawOfferRejectedFault> fault)
    {
        ArgumentNullException.ThrowIfNull(fault);

        DrawOfferRefusal refusal = ToRefusal(fault.Detail.Reason);
        return new DrawOfferRejectedException(refusal, fault.Detail.MovesLeft, fault);
    }

    public static PlacedWallOrientation ToPlacedOrientation(WallOrientation orientation)
    {
        return orientation switch
        {
            WallOrientation.Horizontal => PlacedWallOrientation.Horizontal,
            WallOrientation.Vertical => PlacedWallOrientation.Vertical,
            _ => throw new ArgumentOutOfRangeException(
                                nameof(orientation),
                                orientation,
                                "Unsupported wall orientation."),
        };
    }

    private static WallOrientation ToContractOrientation(PlacedWallOrientation orientation)
    {
        return orientation switch
        {
            PlacedWallOrientation.Horizontal => WallOrientation.Horizontal,
            PlacedWallOrientation.Vertical => WallOrientation.Vertical,
            _ => throw new ArgumentOutOfRangeException(
                                nameof(orientation),
                                orientation,
                                "Unsupported wall orientation."),
        };
    }

    private static DrawOfferRefusal ToRefusal(DrawOfferRejectionReason reason)
    {
        return reason switch
        {
            DrawOfferRejectionReason.NotTwoPlayers => DrawOfferRefusal.NotTwoPlayers,
            DrawOfferRejectionReason.AlreadyOffered => DrawOfferRefusal.AlreadyOffered,
            DrawOfferRejectionReason.TooSoon => DrawOfferRefusal.TooSoon,
            _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unsupported draw offer rejection."),
        };
    }

    private static WallPlacementRejection ToRejection(WallRejectionReason reason)
    {
        return reason switch
        {
            WallRejectionReason.NoWallsLeft => WallPlacementRejection.NoWallsLeft,
            WallRejectionReason.OutOfBoard => WallPlacementRejection.OutOfBoard,
            WallRejectionReason.GrooveTaken => WallPlacementRejection.GrooveTaken,
            WallRejectionReason.WouldBlockPlayer => WallPlacementRejection.WouldBlockPlayer,
            _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unsupported wall rejection reason."),
        };
    }

    public static PreviewedAbandonment ToPreviewedAbandonment(AbandonmentPreview preview)
    {
        ArgumentNullException.ThrowIfNull(preview);

        return new PreviewedAbandonment
        {
            IsRanked = preview.IsRanked,
            InitialElo = preview.InitialElo,
            FinalElo = preview.FinalElo,
            Placement = preview.Placement,
            ActivePlayerCount = preview.ActivePlayerCount,
        };
    }

    public static EndedMatchReason ToEndedMatchReason(MatchEndReason endReason)
    {
        return endReason switch
        {
            MatchEndReason.Goal => EndedMatchReason.Goal,
            MatchEndReason.Timeout => EndedMatchReason.Timeout,
            MatchEndReason.Resignation => EndedMatchReason.Resignation,
            MatchEndReason.Draw => EndedMatchReason.Draw,
            MatchEndReason.Abandonment => EndedMatchReason.Abandonment,
            MatchEndReason.Disconnection => EndedMatchReason.Disconnection,
            _ => throw new ArgumentOutOfRangeException(nameof(endReason), endReason, "Unsupported match end reason."),
        };
    }

    public static ParticipationEndedEventArgs ToParticipationEndedEventArgs(
        ParticipationEndedNotification notification)
    {
        EndedMatchReason endReason = ToEndedMatchReason(notification.EndReason);
        IReadOnlyList<PlayerStanding> standings = ToPlayerStandings(notification.Standings);
        return new ParticipationEndedEventArgs
        {
            MatchId = notification.MatchId,
            EndReason = endReason,
            DepartingTurnOrder = notification.DepartingTurnOrder,
            ActivePlayerCount = notification.ActivePlayerCount,
            IsRanked = notification.IsRanked,
            NextTurnOrder = notification.NextTurnOrder,
            NextMoveNumber = notification.NextMoveNumber,
            MoveCount = notification.MoveCount,
            PlayedSeconds = notification.PlayedSeconds,
            Standings = standings,
        };
    }

    public static MatchEndedEventArgs ToMatchEndedEventArgs(MatchEndedNotification notification)
    {
        EndedMatchReason endReason = ToEndedMatchReason(notification.EndReason);
        IReadOnlyList<PlayerStanding> standings = ToPlayerStandings(notification.Standings);
        return new MatchEndedEventArgs
        {
            MatchId = notification.MatchId,
            EndReason = endReason,
            DecidingTurnOrder = notification.DecidingTurnOrder,
            IsRanked = notification.IsRanked,
            MoveCount = notification.MoveCount,
            PlayedSeconds = notification.PlayedSeconds,
            Standings = standings,
        };
    }

    private static IReadOnlyList<PlayerStanding> ToPlayerStandings(MatchStanding[]? standings)
    {
        MatchStanding[] notifiedStandings = standings ?? [];
        IEnumerable<PlayerStanding> playerStandings = notifiedStandings.Select(ToPlayerStanding);
        return [.. playerStandings];
    }

    private static PlayerStanding ToPlayerStanding(MatchStanding standing)
    {
        StandingResult result = ToStandingResult(standing.Result);
        var playerStanding = new PlayerStanding
        {
            TurnOrder = standing.TurnOrder,
            Result = result,
            Placement = standing.Placement,
            EndReason = null,
            InitialElo = standing.InitialElo,
            FinalElo = standing.FinalElo,
            RemainingWalls = standing.RemainingWalls,
        };
        if (standing.EndReason is null)
        {
            return playerStanding;
        }

        EndedMatchReason endReason = ToEndedMatchReason(standing.EndReason.Value);
        return playerStanding with { EndReason = endReason };
    }

    private static StandingResult ToStandingResult(ParticipationResult? result)
    {
        return result switch
        {
            null => StandingResult.StillPlaying,
            ParticipationResult.Won => StandingResult.Won,
            ParticipationResult.Lost => StandingResult.Lost,
            ParticipationResult.Draw => StandingResult.Draw,
            _ => throw new ArgumentOutOfRangeException(nameof(result), result, "Unsupported participation result."),
        };
    }
}
