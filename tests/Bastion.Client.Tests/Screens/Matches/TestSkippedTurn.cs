using System;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Matches.Connection;
using Bastion.Client.Networking.Matches.Moves;
using Bastion.Client.Networking.Notifications.Matches;
using Bastion.Client.Screens.Matches;
using Bastion.Client.Tests.Fakes;
using Bastion.Domain.Matches;
using Bastion.Domain.Matches.Boards;
using Xunit;

namespace Bastion.Client.Tests.Screens.Matches;

public sealed class TestSkippedTurn : IDisposable
{
    private const string FirstForwardSquare = "e2";
    private const string SecondForwardSquare = "e8";
    private const string FourthForwardSquare = "h5";
    private const string CornerSquare = "a1";
    private const string NextToTheCornerSquare = "a2";
    private const string AfterNextToTheCornerSquare = "a3";
    private const string CornerWallGroove = "a1";
    private const short ThirdMoveNumber = 3;
    private const short FourthMoveNumber = 4;
    private const short FifthMoveNumber = 5;
    private const byte NoWalls = 0;
    private const byte OneWall = 1;

    private static readonly DateTimeOffset _startedAt = new(2026, 11, 15, 18, 0, 0, TimeSpan.Zero);

    private readonly FakeMatchClient _matchClient = new();
    private readonly ManualTimeProvider _timeProvider = new(_startedAt);
    private readonly JoinedMatch _joinedMatch = JoinedMatchSampleFactory.CreateFourPlayerWithOwnThirdTurn();
    private readonly MatchPlayViewModel _matchPlay;

    public TestSkippedTurn()
    {
        Func<MatchPlayViewModel> createMatchPlay = () => new MatchPlayViewModel(
            _joinedMatch,
            _matchClient,
            _timeProvider);
        _matchPlay = InlineUiContext.CreateViewModel(createMatchPlay);
    }

    public void Dispose()
    {
        _matchPlay.Dispose();
    }

    [Fact]
    public void PawnMoved_TurnJumpsOverTheOwnPlayer_ShowsTheSkippedTurn()
    {
        MoveFirstRival(Match.SecondTurnOrder);

        MoveSecondRival(Match.FourthTurnOrder);

        Assert.Equal(Strings.MatchTurnSkipped, _matchPlay.NoticeText);
    }

    [Fact]
    public void PawnMoved_TurnComesBackToTheSameRival_ShowsTheSkippedTurn()
    {
        MoveFirstRival(Match.FirstTurnOrder);

        Assert.Equal(Strings.MatchTurnSkipped, _matchPlay.NoticeText);
    }

    [Fact]
    public void PawnMoved_TurnReachesTheOwnPlayer_ShowsNothing()
    {
        MoveFirstRival(Match.SecondTurnOrder);

        MoveSecondRival(Match.ThirdTurnOrder);

        Assert.False(_matchPlay.HasNotice);
    }

    [Fact]
    public void PawnMoved_TurnDidNotReachTheOwnPlayerYet_ShowsNothing()
    {
        MoveFirstRival(Match.SecondTurnOrder);

        Assert.False(_matchPlay.HasNotice);
    }

    [Fact]
    public void PawnMoved_TurnPassedAfterTheOwnPlayer_ShowsNothing()
    {
        _matchPlay.ApplyRejoinedMatch(CreateStateInTheTurnOf(Match.FourthTurnOrder));

        Move(JoinedMatchSampleFactory.ThirdRivalNickname, FourthForwardSquare, (Match.FirstTurnOrder, FifthMoveNumber));

        Assert.False(_matchPlay.HasNotice);
    }

    [Fact]
    public void PawnMoved_AfterTheSkippedTurn_RemovesTheNotice()
    {
        MoveFirstRival(Match.SecondTurnOrder);
        MoveSecondRival(Match.FourthTurnOrder);

        Move(
            JoinedMatchSampleFactory.ThirdRivalNickname,
            FourthForwardSquare,
            (Match.FirstTurnOrder, FourthMoveNumber));

        Assert.False(_matchPlay.HasNotice);
    }

    [Fact]
    public void ParticipationEnded_TurnJumpsOverTheOwnPlayer_ShowsTheSkippedTurn()
    {
        ParticipationEndedEventArgs departure = MatchEndSampleFactory.CreateFourPlayerDeparture(
            Match.FirstTurnOrder,
            Match.FourthTurnOrder,
            Match.FirstMoveNumber);

        _matchClient.RaiseParticipationEnded(departure);

        Assert.Equal(Strings.MatchTurnSkipped, _matchPlay.NoticeText);
    }

    [Fact]
    public void ParticipationEnded_RivalWithoutTheTurnLeft_ShowsNothing()
    {
        ParticipationEndedEventArgs departure = MatchEndSampleFactory.CreateFourPlayerDeparture(
            Match.FourthTurnOrder,
            Match.FirstTurnOrder,
            Match.FirstMoveNumber);

        _matchClient.RaiseParticipationEnded(departure);

        Assert.False(_matchPlay.HasNotice);
    }

    [Fact]
    public async Task SelectSquare_BlockedPawnWithWalls_AsksForAWall()
    {
        _matchPlay.ApplyRejoinedMatch(CreateStateWithBlockedPawn(OneWall));

        await SelectOwnPawn();

        Assert.Equal(Strings.MatchPawnBlocked, _matchPlay.NoticeText);
    }

    [Fact]
    public async Task SelectSquare_BlockedPawnWithoutWalls_ShowsNothing()
    {
        _matchPlay.ApplyRejoinedMatch(CreateStateWithBlockedPawn(NoWalls));

        await SelectOwnPawn();

        Assert.False(_matchPlay.HasNotice);
    }

    [Fact]
    public async Task SelectSquare_PawnThatCanMove_ShowsNothing()
    {
        _matchPlay.ApplyRejoinedMatch(CreateStateInTheTurnOf(Match.ThirdTurnOrder));

        await SelectOwnPawn();

        Assert.False(_matchPlay.HasNotice);
    }

    private static RejoinedPlayer CreatePlayer(byte turnOrder, string square, byte remainingWalls)
    {
        return new RejoinedPlayer
        {
            TurnOrder = turnOrder,
            Square = square,
            RemainingWalls = remainingWalls,
            RemainingClock = TimeSpan.Zero,
            HasEnded = false,
            IsConnected = true,
            TimeAway = TimeSpan.Zero,
        };
    }

    private RejoinedMatch CreateStateInTheTurnOf(byte turnOrder)
    {
        return CreateState(turnOrder, [], CreatePlayer(Match.ThirdTurnOrder, CornerSquare, OneWall));
    }

    private RejoinedMatch CreateStateWithBlockedPawn(byte ownRemainingWalls)
    {
        var cornerWall = new RejoinedMove
        {
            MoveNumber = Match.FirstMoveNumber,
            TurnOrder = Match.FirstTurnOrder,
            IsWall = true,
            Groove = CornerWallGroove,
            Orientation = PlacedWallOrientation.Vertical,
        };
        return CreateState(
            Match.ThirdTurnOrder,
            [cornerWall],
            CreatePlayer(Match.ThirdTurnOrder, CornerSquare, ownRemainingWalls));
    }

    private RejoinedMatch CreateState(byte currentTurnOrder, RejoinedMove[] moves, RejoinedPlayer own)
    {
        return new RejoinedMatch
        {
            FoundMatch = _joinedMatch.FoundMatch,
            Players =
            [
                CreatePlayer(Match.FirstTurnOrder, NextToTheCornerSquare, NoWalls),
                CreatePlayer(Match.SecondTurnOrder, AfterNextToTheCornerSquare, NoWalls),
                own,
                CreatePlayer(Match.FourthTurnOrder, FourthForwardSquare, NoWalls),
            ],
            Moves = moves,
            CurrentTurnOrder = currentTurnOrder,
            NextMoveNumber = FourthMoveNumber,
            TurnElapsed = TimeSpan.Zero,
            PendingDrawOffererTurnOrder = 0,
            DrawMovesLeft = 0,
        };
    }

    private Task SelectOwnPawn()
    {
        BoardCoordinates ownPawn = BoardLayout.ParseSquare(CornerSquare);
        return _matchPlay.SelectSquare(ownPawn);
    }

    private void MoveFirstRival(byte nextTurnOrder)
    {
        Move(
            JoinedMatchSampleFactory.RivalNickname,
            FirstForwardSquare,
            (nextTurnOrder, PawnMovedSampleFactory.SecondMoveNumber));
    }

    private void MoveSecondRival(byte nextTurnOrder)
    {
        Move(JoinedMatchSampleFactory.SecondRivalNickname, SecondForwardSquare, (nextTurnOrder, ThirdMoveNumber));
    }

    private void Move(string moverNickname, string toSquare, (byte TurnOrder, short MoveNumber) next)
    {
        var pawnMove = new PawnMovedEventArgs
        {
            MatchId = JoinedMatchSampleFactory.MatchId,
            MoverNickname = moverNickname,
            ToSquare = toSquare,
            NextTurnOrder = next.TurnOrder,
            NextMoveNumber = next.MoveNumber,
            RemainingClockMilliseconds = null,
        };
        _matchClient.RaisePawnMoved(pawnMove);
    }
}
