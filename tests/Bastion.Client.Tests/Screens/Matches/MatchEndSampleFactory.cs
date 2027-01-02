using System.Collections.Generic;
using System.Linq;
using Bastion.Client.Networking.Matches.Closure;
using Bastion.Client.Networking.Notifications.Matches;
using Bastion.Domain.Matches;

namespace Bastion.Client.Tests.Screens.Matches;

public static class MatchEndSampleFactory
{
    public const int MoveCount = 37;
    public const byte OwnRemainingWalls = 3;
    public const int TwoActivePlayers = 2;
    public const int ThreeActivePlayers = 3;
    public const byte SecondPlacement = 2;

    private const short OwnInitialElo = 1210;
    private const short OwnWinFinalElo = 1222;
    private const short OwnLossFinalElo = 1190;
    private const short RivalInitialElo = 1000;
    private const int PlayedSeconds = 768;
    private const short RivalWinFinalElo = 1020;
    private const short RivalLossFinalElo = 988;
    private const byte RivalRemainingWalls = 4;
    private const short FourPlayerNextMoveNumber = 40;
    private const byte FirstPlacement = 1;
    private const byte ThirdPlacement = 3;
    private const byte LastPlacement = 4;

    public static MatchEndedEventArgs CreateOwnGoalWin(byte ownTurnOrder)
    {
        PlayerStanding own = CreateStanding(ownTurnOrder, StandingResult.Won, (OwnInitialElo, OwnWinFinalElo));
        byte rivalTurnOrder = FindRivalTurnOrder(ownTurnOrder);
        (short? Initial, short? Final) rivalElo = (RivalInitialElo, RivalLossFinalElo);
        PlayerStanding rival = CreateStanding(rivalTurnOrder, StandingResult.Lost, rivalElo);
        PlayerStanding[] standings = OrderByTurn(own, rival);
        return CreateEnd(EndedMatchReason.Goal, ownTurnOrder, standings);
    }

    public static MatchEndedEventArgs CreateRivalGoalWin(byte ownTurnOrder)
    {
        PlayerStanding own = CreateStanding(ownTurnOrder, StandingResult.Lost, (OwnInitialElo, OwnLossFinalElo));
        byte rivalTurnOrder = FindRivalTurnOrder(ownTurnOrder);
        PlayerStanding rival = CreateStanding(rivalTurnOrder, StandingResult.Won, (RivalInitialElo, RivalWinFinalElo));
        PlayerStanding[] standings = OrderByTurn(own, rival);
        return CreateEnd(EndedMatchReason.Goal, rivalTurnOrder, standings);
    }

    public static MatchEndedEventArgs CreateRivalAbandonment(byte ownTurnOrder)
    {
        PlayerStanding own = CreateStanding(ownTurnOrder, StandingResult.Won, (OwnInitialElo, OwnWinFinalElo));
        byte rivalTurnOrder = FindRivalTurnOrder(ownTurnOrder);
        (short? Initial, short? Final) rivalElo = (RivalInitialElo, RivalLossFinalElo);
        PlayerStanding rival = CreateStanding(rivalTurnOrder, StandingResult.Lost, rivalElo);
        PlayerStanding[] standings = OrderByTurn(own, rival);
        return CreateEnd(EndedMatchReason.Abandonment, rivalTurnOrder, standings);
    }

    public static MatchEndedEventArgs CreateOwnAbandonment(byte ownTurnOrder)
    {
        PlayerStanding own = CreateStanding(ownTurnOrder, StandingResult.Lost, (OwnInitialElo, OwnLossFinalElo));
        byte rivalTurnOrder = FindRivalTurnOrder(ownTurnOrder);
        PlayerStanding rival = CreateStanding(rivalTurnOrder, StandingResult.Won, (RivalInitialElo, RivalWinFinalElo));
        PlayerStanding[] standings = OrderByTurn(own, rival);
        return CreateEnd(EndedMatchReason.Abandonment, ownTurnOrder, standings);
    }

    public static MatchEndedEventArgs CreateAgreedDrawWithTheSameElo()
    {
        PlayerStanding[] standings =
        [
            CreateStanding(Match.FirstTurnOrder, StandingResult.Draw, (RivalInitialElo, RivalInitialElo)),
            CreateStanding(Match.SecondTurnOrder, StandingResult.Draw, (RivalInitialElo, RivalInitialElo)),
        ];
        return CreateEnd(EndedMatchReason.Draw, Match.FirstTurnOrder, standings);
    }

    public static MatchEndedEventArgs CreatePrivateOwnGoalWin(byte ownTurnOrder)
    {
        PlayerStanding own = CreateStanding(ownTurnOrder, StandingResult.Won, (null, null));
        byte rivalTurnOrder = FindRivalTurnOrder(ownTurnOrder);
        PlayerStanding rival = CreateStanding(rivalTurnOrder, StandingResult.Lost, (null, null));
        PlayerStanding[] standings = OrderByTurn(own, rival);
        return new MatchEndedEventArgs
        {
            MatchId = JoinedMatchSampleFactory.MatchId,
            EndReason = EndedMatchReason.Goal,
            DecidingTurnOrder = ownTurnOrder,
            IsRanked = false,
            MoveCount = MoveCount,
            PlayedSeconds = PlayedSeconds,
            Standings = standings,
        };
    }

    public static MatchEndedEventArgs CreateRankedOwnGoalWinWithoutElo(byte ownTurnOrder)
    {
        PlayerStanding own = CreateStanding(ownTurnOrder, StandingResult.Won, (null, null));
        byte rivalTurnOrder = FindRivalTurnOrder(ownTurnOrder);
        PlayerStanding rival = CreateStanding(rivalTurnOrder, StandingResult.Lost, (null, null));
        PlayerStanding[] standings = OrderByTurn(own, rival);
        return CreateEnd(EndedMatchReason.Goal, ownTurnOrder, standings);
    }

    public static MatchEndedEventArgs CreateFirstTurnDisconnection(
        byte absentTurnOrder,
        StandingResult firstTurnResult,
        int moveCount)
    {
        PlayerStanding first = CreateStanding(Match.FirstTurnOrder, firstTurnResult, (OwnInitialElo, null));
        StandingResult secondTurnResult = FindOppositeResult(firstTurnResult);
        PlayerStanding second = CreateStanding(Match.SecondTurnOrder, secondTurnResult, (RivalInitialElo, null));
        return new MatchEndedEventArgs
        {
            MatchId = JoinedMatchSampleFactory.MatchId,
            EndReason = EndedMatchReason.Disconnection,
            DecidingTurnOrder = absentTurnOrder,
            IsRanked = true,
            MoveCount = moveCount,
            PlayedSeconds = PlayedSeconds,
            Standings = [first, second],
        };
    }

    public static MatchEndedEventArgs CreateFourPlayerSecondTurnDisconnection()
    {
        PlayerStanding own = CreateStanding(Match.ThirdTurnOrder, StandingResult.Lost, (OwnInitialElo, OwnLossFinalElo))
            with { Placement = SecondPlacement };
        PlayerStanding[] standings =
        [
            CreateDepartedStanding(Match.FirstTurnOrder, FirstPlacement, EndedMatchReason.Goal),
            CreateDepartedStanding(Match.SecondTurnOrder, LastPlacement, EndedMatchReason.Disconnection),
            own,
            CreateDepartedStanding(Match.FourthTurnOrder, ThirdPlacement, EndedMatchReason.Abandonment),
        ];
        return new MatchEndedEventArgs
        {
            MatchId = JoinedMatchSampleFactory.MatchId,
            EndReason = EndedMatchReason.Disconnection,
            DecidingTurnOrder = Match.SecondTurnOrder,
            IsRanked = true,
            MoveCount = MoveCount,
            PlayedSeconds = PlayedSeconds,
            Standings = standings,
        };
    }

    public static ParticipationEndedEventArgs CreateRankedOwnThirdTurnDisconnection()
    {
        PlayerStanding[] standings =
        [
            CreateStanding(Match.FirstTurnOrder, StandingResult.StillPlaying, (null, null)),
            CreateStanding(Match.SecondTurnOrder, StandingResult.StillPlaying, (null, null)),
            CreateDepartedStanding(Match.ThirdTurnOrder, LastPlacement, EndedMatchReason.Disconnection),
            CreateStanding(Match.FourthTurnOrder, StandingResult.StillPlaying, (null, null)),
        ];
        return new ParticipationEndedEventArgs
        {
            MatchId = JoinedMatchSampleFactory.MatchId,
            EndReason = EndedMatchReason.Disconnection,
            DepartingTurnOrder = Match.ThirdTurnOrder,
            ActivePlayerCount = ThreeActivePlayers,
            IsRanked = true,
            NextTurnOrder = Match.FourthTurnOrder,
            NextMoveNumber = FourPlayerNextMoveNumber,
            MoveCount = MoveCount,
            PlayedSeconds = PlayedSeconds,
            Standings = standings,
        };
    }

    public static ParticipationEndedEventArgs CreateOwnThirdTurnSecondPlace()
    {
        PlayerStanding[] standings =
        [
            CreateDepartedStanding(Match.FirstTurnOrder, FirstPlacement, EndedMatchReason.Goal),
            CreateStanding(Match.SecondTurnOrder, StandingResult.StillPlaying, (null, null)),
            CreateDepartedStanding(Match.ThirdTurnOrder, SecondPlacement, EndedMatchReason.Goal),
            CreateStanding(Match.FourthTurnOrder, StandingResult.StillPlaying, (null, null)),
        ];
        return new ParticipationEndedEventArgs
        {
            MatchId = JoinedMatchSampleFactory.MatchId,
            EndReason = EndedMatchReason.Goal,
            DepartingTurnOrder = Match.ThirdTurnOrder,
            ActivePlayerCount = TwoActivePlayers,
            IsRanked = false,
            NextTurnOrder = Match.FourthTurnOrder,
            NextMoveNumber = FourPlayerNextMoveNumber,
            MoveCount = MoveCount,
            PlayedSeconds = PlayedSeconds,
            Standings = standings,
        };
    }

    public static ParticipationEndedEventArgs CreateRankedOwnThirdTurnSecondPlace()
    {
        ParticipationEndedEventArgs privateEnd = CreateOwnThirdTurnSecondPlace();
        IEnumerable<PlayerStanding> standings = privateEnd.Standings.Select(standing => standing.TurnOrder == Match.ThirdTurnOrder
            ? standing with { InitialElo = OwnInitialElo, FinalElo = OwnWinFinalElo }
            : standing);
        return new ParticipationEndedEventArgs
        {
            MatchId = privateEnd.MatchId,
            EndReason = privateEnd.EndReason,
            DepartingTurnOrder = privateEnd.DepartingTurnOrder,
            ActivePlayerCount = privateEnd.ActivePlayerCount,
            IsRanked = true,
            NextTurnOrder = privateEnd.NextTurnOrder,
            NextMoveNumber = privateEnd.NextMoveNumber,
            MoveCount = privateEnd.MoveCount,
            PlayedSeconds = privateEnd.PlayedSeconds,
            Standings = [.. standings],
        };
    }

    public static ParticipationEndedEventArgs CreateDeparture(
        int matchId,
        byte departingTurnOrder,
        EndedMatchReason endReason)
    {
        PlayerStanding departing = CreateDepartedStanding(departingTurnOrder, LastPlacement, endReason);
        return new ParticipationEndedEventArgs
        {
            MatchId = matchId,
            EndReason = endReason,
            DepartingTurnOrder = departingTurnOrder,
            ActivePlayerCount = TwoActivePlayers,
            IsRanked = false,
            NextTurnOrder = Match.FirstTurnOrder,
            NextMoveNumber = FourPlayerNextMoveNumber,
            MoveCount = MoveCount,
            PlayedSeconds = PlayedSeconds,
            Standings = [departing],
        };
    }

    public static ParticipationEndedEventArgs CreateFirstTurnDeparture(short nextMoveNumber)
    {
        return CreateFourPlayerDeparture(Match.FirstTurnOrder, Match.SecondTurnOrder, nextMoveNumber);
    }

    public static ParticipationEndedEventArgs CreateSecondTurnDeparture(short nextMoveNumber)
    {
        return CreateFourPlayerDeparture(Match.SecondTurnOrder, Match.ThirdTurnOrder, nextMoveNumber);
    }

    public static ParticipationEndedEventArgs CreateFourPlayerDeparture(
        byte departingTurnOrder,
        byte nextTurnOrder,
        short nextMoveNumber)
    {
        PlayerStanding departing = CreateDepartedStanding(
            departingTurnOrder,
            LastPlacement,
            EndedMatchReason.Abandonment);
        return new ParticipationEndedEventArgs
        {
            MatchId = JoinedMatchSampleFactory.MatchId,
            EndReason = EndedMatchReason.Abandonment,
            DepartingTurnOrder = departingTurnOrder,
            ActivePlayerCount = ThreeActivePlayers,
            IsRanked = false,
            NextTurnOrder = nextTurnOrder,
            NextMoveNumber = nextMoveNumber,
            MoveCount = MoveCount,
            PlayedSeconds = PlayedSeconds,
            Standings = [departing],
        };
    }

    private static MatchEndedEventArgs CreateEnd(
        EndedMatchReason endReason,
        byte decidingTurnOrder,
        PlayerStanding[] standings)
    {
        return new MatchEndedEventArgs
        {
            MatchId = JoinedMatchSampleFactory.MatchId,
            EndReason = endReason,
            DecidingTurnOrder = decidingTurnOrder,
            IsRanked = true,
            MoveCount = MoveCount,
            PlayedSeconds = PlayedSeconds,
            Standings = standings,
        };
    }

    private static StandingResult FindOppositeResult(StandingResult result)
    {
        if (result == StandingResult.Won)
        {
            return StandingResult.Lost;
        }

        if (result == StandingResult.Lost)
        {
            return StandingResult.Won;
        }

        return result;
    }

    private static byte FindRivalTurnOrder(byte ownTurnOrder)
    {
        return ownTurnOrder == Match.FirstTurnOrder ? Match.SecondTurnOrder : Match.FirstTurnOrder;
    }

    private static PlayerStanding[] OrderByTurn(PlayerStanding own, PlayerStanding rival)
    {
        if (own.TurnOrder < rival.TurnOrder)
        {
            return [own, rival];
        }

        return [rival, own];
    }

    private static PlayerStanding CreateStanding(
        byte turnOrder,
        StandingResult result,
        (short? Initial, short? Final) elo)
    {
        return new PlayerStanding
        {
            TurnOrder = turnOrder,
            Result = result,
            Placement = null,
            EndReason = null,
            InitialElo = elo.Initial,
            FinalElo = elo.Final,
            RemainingWalls = result == StandingResult.Lost ? RivalRemainingWalls : OwnRemainingWalls,
        };
    }

    private static PlayerStanding CreateDepartedStanding(byte turnOrder, byte placement, EndedMatchReason endReason)
    {
        StandingResult result = placement == FirstPlacement ? StandingResult.Won : StandingResult.Lost;
        return new PlayerStanding
        {
            TurnOrder = turnOrder,
            Result = result,
            Placement = placement,
            EndReason = endReason,
            InitialElo = null,
            FinalElo = null,
            RemainingWalls = OwnRemainingWalls,
        };
    }
}
