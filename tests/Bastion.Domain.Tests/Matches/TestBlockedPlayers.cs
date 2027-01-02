using System;
using System.Collections.Generic;
using Bastion.Domain.Matches;
using Bastion.Domain.Matches.Boards;
using Bastion.Domain.Tests.GameModes;
using Xunit;

namespace Bastion.Domain.Tests.Matches;

public sealed class TestBlockedPlayers
{
    private const int FiveMinutes = 5;
    private const short MoveNumberAfterTheLastPlay = 29;

    private static readonly DateTime _clockRanOutAt = BlockedPawnMatchFactory.PlayedAt.AddMinutes(FiveMinutes);

    [Fact]
    public void MovePawn_NextPlayerHasNothingToPlay_PassesTheTurnToTheFollowingPlayer()
    {
        Match match = BlockedPawnMatchFactory.CreateBeforeLastPawnMove(BlockedPawnMatchFactory.SingleWall);

        PlayLastPawnMove(match);

        Assert.Equal(Match.SecondTurnOrder, match.CurrentTurnOrder);
    }

    [Fact]
    public void MovePawn_NextPlayerHasNothingToPlay_LeavesThePawnWithoutSquares()
    {
        Match match = BlockedPawnMatchFactory.CreateBeforeLastPawnMove(BlockedPawnMatchFactory.SingleWall);

        PlayLastPawnMove(match);

        IReadOnlyList<BoardCoordinates> reachableSquares = match.ListReachableSquares(
            BlockedPawnMatchFactory.FirstAccountId,
            GameModeSampleFactory.ClassicBoardSize);
        Assert.Empty(reachableSquares);
    }

    [Fact]
    public void MovePawn_NextPlayerHasNothingToPlay_CountsOneMove()
    {
        Match match = BlockedPawnMatchFactory.CreateBeforeLastPawnMove(BlockedPawnMatchFactory.SingleWall);

        PlayLastPawnMove(match);

        Assert.Equal(MoveNumberAfterTheLastPlay, match.GetNextMoveNumber());
    }

    [Fact]
    public void MovePawn_BlockedPlayerHasWalls_GivesThemTheTurn()
    {
        Match match = BlockedPawnMatchFactory.CreateBeforeLastPawnMove(BlockedPawnMatchFactory.TwoWalls);

        PlayLastPawnMove(match);

        Assert.Equal(Match.FirstTurnOrder, match.CurrentTurnOrder);
    }

    [Fact]
    public void PlaceWall_NextPlayerHasNothingToPlay_PassesTheTurnToTheFollowingPlayer()
    {
        Match match = BlockedPawnMatchFactory.CreateBeforeLastWall();

        BlockedPawnMatchFactory.Play(match, BlockedPawnMatchFactory.LastWall, BlockedPawnMatchFactory.PlayedAt);

        Assert.Equal(Match.SecondTurnOrder, match.CurrentTurnOrder);
    }

    [Fact]
    public void MovePawn_GoalBeforeABlockedPlayer_PassesTheTurnToTheFollowingPlayer()
    {
        Match match = BlockedPawnMatchFactory.CreateBeforeReachingTheGoal();

        BlockedPawnMatchFactory.Play(
            match,
            BlockedPawnMatchFactory.LastStepToTheGoal,
            BlockedPawnMatchFactory.PlayedAt);

        Assert.Equal(Match.SecondTurnOrder, match.CurrentTurnOrder);
    }

    [Fact]
    public void SkipBlockedPlayers_TurnOfABlockedPlayer_PassesTheTurn()
    {
        Match match = BlockedPawnMatchFactory.CreateBeforeLastPawnMove(BlockedPawnMatchFactory.SingleWall);
        match.Abandon(BlockedPawnMatchFactory.FourthAccountId, BlockedPawnMatchFactory.PlayedAt);

        match.SkipBlockedPlayers(GameModeSampleFactory.ClassicBoardSize);

        Assert.Equal(Match.SecondTurnOrder, match.CurrentTurnOrder);
    }

    [Fact]
    public void SkipBlockedPlayers_TurnOfAPlayerWhoCanMove_KeepsTheTurn()
    {
        Match match = BlockedPawnMatchFactory.CreateBeforeLastPawnMove(BlockedPawnMatchFactory.SingleWall);

        match.SkipBlockedPlayers(GameModeSampleFactory.ClassicBoardSize);

        Assert.Equal(Match.FourthTurnOrder, match.CurrentTurnOrder);
    }

    [Fact]
    public void ResolveAbsence_NextPlayerHasNothingToPlay_PassesTheTurnToTheFollowingPlayer()
    {
        Match match = BlockedPawnMatchFactory.CreateBeforeLastPawnMove(BlockedPawnMatchFactory.SingleWall);
        match.Disconnect(BlockedPawnMatchFactory.FourthAccountId, BlockedPawnMatchFactory.PlayedAt);
        DateTime resolvedAt = BlockedPawnMatchFactory.PlayedAt + MatchConnectionPolicy.ReturnDelay;

        match.ResolveAbsence(resolvedAt, GameModeSampleFactory.ClassicBoardSize);

        Assert.Equal(Match.SecondTurnOrder, match.CurrentTurnOrder);
    }

    [Fact]
    public void SkipBlockedPlayers_MatchOver_KeepsTheTurn()
    {
        Match match = BlockedPawnMatchFactory.CreateBeforeLastPawnMove(BlockedPawnMatchFactory.SingleWall);
        match.ExpireClock(_clockRanOutAt);
        match.Abandon(BlockedPawnMatchFactory.SecondAccountId, _clockRanOutAt);
        match.Abandon(BlockedPawnMatchFactory.ThirdAccountId, _clockRanOutAt);

        match.SkipBlockedPlayers(GameModeSampleFactory.ClassicBoardSize);

        Assert.Equal(Match.FirstTurnOrder, match.CurrentTurnOrder);
    }

    private static void PlayLastPawnMove(Match match)
    {
        BlockedPawnMatchFactory.Play(match, BlockedPawnMatchFactory.LastPawnMove, BlockedPawnMatchFactory.PlayedAt);
    }
}
