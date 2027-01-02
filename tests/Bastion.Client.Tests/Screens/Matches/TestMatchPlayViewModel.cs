using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Matches.Closure;
using Bastion.Client.Networking.Matches.Connection;
using Bastion.Client.Networking.Matches.Moves;
using Bastion.Client.Networking.Notifications.Matches;
using Bastion.Client.Screens.Matches;
using Bastion.Client.Tests.Fakes;
using Bastion.Domain.Matches;
using Bastion.Domain.Matches.Boards;
using Bastion.Domain.Matches.Walls;
using Xunit;

namespace Bastion.Client.Tests.Screens.Matches;

public sealed class TestMatchPlayViewModel : IDisposable
{
    private const int OtherMatchId = 40;
    private const string ForwardSquare = "e2";
    private const string UnreadableSquare = "?";
    private const int CenterColumnIndex = 4;
    private const int RightColumnIndex = 5;
    private const int LeftColumnIndex = 3;
    private const int FirstRowIndex = 0;
    private const int SecondRowIndex = 1;
    private const int ThirdRowIndex = 2;
    private const int LastRowIndex = 8;
    private const int BeforeLastRowIndex = 7;
    private const int FourthRowIndex = 3;
    private const string GrooveAheadOfSecondPawn = "e8";
    private const string CenterGroove = "e4";
    private const string SecondForwardSquare = "e8";
    private const short ThirdMoveNumber = 3;

    private static readonly BoardCoordinates _firstStart = new(CenterColumnIndex, FirstRowIndex);
    private static readonly BoardCoordinates _secondStart = new(CenterColumnIndex, LastRowIndex);
    private static readonly BoardCoordinates _forward = new(CenterColumnIndex, SecondRowIndex);
    private static readonly BoardCoordinates _rightOfFirstStart = new(RightColumnIndex, FirstRowIndex);
    private static readonly BoardCoordinates _leftOfFirstStart = new(LeftColumnIndex, FirstRowIndex);

    private static readonly BoardCoordinates _secondForward = new(
        CenterColumnIndex,
        BeforeLastRowIndex);

    private static readonly BoardCoordinates _centerGrooveCoordinates = new(
        CenterColumnIndex,
        FourthRowIndex);

    private static readonly BoardCoordinates _twoSquaresForward = new(
        CenterColumnIndex,
        ThirdRowIndex);

    private static readonly Wall _centerWall = new(_centerGrooveCoordinates, WallOrientation.Horizontal);
    private static readonly DateTimeOffset _startedAt = new(2026, 11, 15, 18, 0, 0, TimeSpan.Zero);

    private static readonly TimeSpan _moveNotificationWait = TimeSpan.FromSeconds(
        MatchPlayViewModel.MoveNotificationWaitSeconds);

    private static readonly TimeSpan _fiveMinutes = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan _fourMinutes = TimeSpan.FromMinutes(4);
    private static readonly TimeSpan _fourAndAHalfMinutes = TimeSpan.FromSeconds(270);
    private static readonly TimeSpan _oneMinute = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan _halfMinute = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan _tenMinutes = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan _partOfOpening = TimeSpan.FromSeconds(2);

    private readonly FakeMatchClient _matchClient = new();
    private readonly ManualTimeProvider _timeProvider = new(_startedAt);
    private readonly List<MatchPlayViewModel> _viewModels = [];

    public void Dispose()
    {
        _viewModels.ForEach(DisposeViewModel);
    }

    [Fact]
    public async Task SelectSquare_OwnPawnOnOwnTurn_ListsReachableSquares()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);
        BoardCoordinates[] expectedSquares = [_forward, _rightOfFirstStart, _leftOfFirstStart];

        await viewModel.SelectSquare(_firstStart);

        Assert.Equal(expectedSquares, viewModel.ReachableSquares);
    }

    [Fact]
    public async Task SelectSquare_OwnPawnOnRivalTurn_ListsNoSquares()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.SecondTurnOrder);

        await viewModel.SelectSquare(_secondStart);

        Assert.Empty(viewModel.ReachableSquares);
    }

    [Fact]
    public async Task SelectSquare_SelectedPawnAgain_ClearsReachableSquares()
    {
        MatchPlayViewModel viewModel = await CreateViewModelWithSelectedPawn();

        await viewModel.SelectSquare(_firstStart);

        Assert.Empty(viewModel.ReachableSquares);
    }

    [Fact]
    public async Task SelectSquare_ReachableSquare_SendsMoveWithNextMoveNumber()
    {
        var expectedMove = new ChosenPawnMove(JoinedMatchSampleFactory.MatchId, Match.FirstMoveNumber, ForwardSquare);
        MatchPlayViewModel viewModel = await CreateViewModelWithSelectedPawn();

        await viewModel.SelectSquare(_forward);

        Assert.Equal(expectedMove, _matchClient.LastMove);
    }

    [Fact]
    public async Task SelectSquare_UnreachableSquare_SendsNothing()
    {
        MatchPlayViewModel viewModel = await CreateViewModelWithSelectedPawn();

        await viewModel.SelectSquare(_twoSquaresForward);

        Assert.Null(_matchClient.LastMove);
    }

    [Fact]
    public async Task SelectSquare_UnreachableSquare_ShowsMoveNotAllowed()
    {
        MatchPlayViewModel viewModel = await CreateViewModelWithSelectedPawn();

        await viewModel.SelectSquare(_twoSquaresForward);

        Assert.Equal(Strings.MatchMoveNotAllowed, viewModel.NoticeText);
    }

    [Fact]
    public async Task SelectSquare_IllegalMove_ShowsMoveNotAllowed()
    {
        MatchPlayViewModel viewModel = await CreateViewModelWithSelectedPawn();
        _matchClient.MoveFailure = new IllegalMoveException();

        await viewModel.SelectSquare(_forward);

        Assert.Equal(Strings.MatchMoveNotAllowed, viewModel.NoticeText);
    }

    [Fact]
    public async Task SelectSquare_ServerUnreachable_ShowsMoveFailed()
    {
        MatchPlayViewModel viewModel = await CreateViewModelWithSelectedPawn();
        _matchClient.MoveFailure = new ServerUnreachableException();

        await viewModel.SelectSquare(_forward);

        Assert.Equal(Strings.MatchMoveFailed, viewModel.NoticeText);
    }

    [Fact]
    public void PawnMoved_RivalMoved_MovesRivalPawn()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.SecondTurnOrder);
        PawnMovedEventArgs rivalMove = CreateRivalFirstMove(JoinedMatchSampleFactory.MatchId);

        _matchClient.RaisePawnMoved(rivalMove);

        BoardCoordinates rivalPawn = viewModel.Pawns[Match.FirstTurnOrder];
        Assert.Equal(_forward, rivalPawn);
    }

    [Fact]
    public void PawnMoved_RivalMoved_GivesTurnToOwnPawn()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.SecondTurnOrder);
        PawnMovedEventArgs rivalMove = CreateRivalFirstMove(JoinedMatchSampleFactory.MatchId);

        _matchClient.RaisePawnMoved(rivalMove);

        Assert.Equal(Match.SecondTurnOrder, viewModel.CurrentTurnOrder);
    }

    [Fact]
    public void PawnMoved_OtherMatch_KeepsRivalPawn()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.SecondTurnOrder);
        PawnMovedEventArgs otherMatchMove = CreateRivalFirstMove(OtherMatchId);

        _matchClient.RaisePawnMoved(otherMatchMove);

        BoardCoordinates rivalPawn = viewModel.Pawns[Match.FirstTurnOrder];
        Assert.Equal(_firstStart, rivalPawn);
    }

    [Fact]
    public void MatchEnded_RivalReachedGoal_NamesRivalWinner()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.SecondTurnOrder);
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateRivalGoalWin(Match.SecondTurnOrder);

        _matchClient.RaiseMatchEnded(matchEnd);

        Assert.Equal(JoinedMatchSampleFactory.RivalNickname, viewModel.WinnerNickname);
    }

    [Fact]
    public void MatchEnded_JoinedMatch_EndsMatch()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateRivalAbandonment(Match.FirstTurnOrder);

        _matchClient.RaiseMatchEnded(matchEnd);

        Assert.True(viewModel.IsMatchOver);
    }

    [Fact]
    public void PawnMoved_RivalMoved_KeepsMatchOpen()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.SecondTurnOrder);
        PawnMovedEventArgs rivalMove = CreateRivalFirstMove(JoinedMatchSampleFactory.MatchId);

        _matchClient.RaisePawnMoved(rivalMove);

        Assert.False(viewModel.IsMatchOver);
    }

    [Fact]
    public void ParticipationEnded_RivalWithTheTurnLeft_TakesNextTurn()
    {
        MatchPlayViewModel viewModel = CreateFourPlayerViewModel();
        ParticipationEndedEventArgs departure = MatchEndSampleFactory.CreateFirstTurnDeparture(Match.FirstMoveNumber);

        _matchClient.RaiseParticipationEnded(departure);

        Assert.Equal(Match.SecondTurnOrder, viewModel.CurrentTurnOrder);
    }

    [Fact]
    public void ParticipationEnded_RivalLeft_RemovesTheirPawn()
    {
        MatchPlayViewModel viewModel = CreateFourPlayerViewModel();
        ParticipationEndedEventArgs departure = MatchEndSampleFactory.CreateFirstTurnDeparture(Match.FirstMoveNumber);

        _matchClient.RaiseParticipationEnded(departure);

        Assert.DoesNotContain(Match.FirstTurnOrder, viewModel.Pawns.Keys);
    }

    [Fact]
    public void ParticipationEnded_OwnDeparture_EndsOwnPlay()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);
        ParticipationEndedEventArgs departure = MatchEndSampleFactory.CreateDeparture(
            JoinedMatchSampleFactory.MatchId,
            Match.FirstTurnOrder,
            EndedMatchReason.Goal);

        _matchClient.RaiseParticipationEnded(departure);

        Assert.True(viewModel.IsMatchOver);
    }

    [Fact]
    public void ParticipationEnded_OwnAbandonment_StopsTheRivalClock()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);
        _timeProvider.Advance(MatchClockPolicy.OpeningDelay);
        ParticipationEndedEventArgs departure = MatchEndSampleFactory.CreateDeparture(
            JoinedMatchSampleFactory.MatchId,
            Match.FirstTurnOrder,
            EndedMatchReason.Abandonment);
        _matchClient.RaiseParticipationEnded(departure);
        TimeSpan clockAtDeparture = viewModel.GetRemainingClock(departure.NextTurnOrder);

        _timeProvider.Advance(_oneMinute);

        Assert.Equal(clockAtDeparture, viewModel.GetRemainingClock(departure.NextTurnOrder));
    }

    [Fact]
    public void WallPlaced_RivalPlacedWall_AddsWall()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.SecondTurnOrder);
        WallPlacedEventArgs rivalWall = CreateRivalFirstWall(CenterGroove);

        _matchClient.RaiseWallPlaced(rivalWall);

        Wall placedWall = viewModel.Walls.Single();
        Assert.Equal(_centerWall, placedWall);
    }

    [Fact]
    public void WallPlaced_RivalPlacedWall_UpdatesRivalWallsLeft()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.SecondTurnOrder);
        WallPlacedEventArgs rivalWall = CreateRivalFirstWall(CenterGroove);

        _matchClient.RaiseWallPlaced(rivalWall);

        byte rivalWallsLeft = viewModel.GetRemainingWalls(Match.FirstTurnOrder);
        Assert.Equal(WallPlacedSampleFactory.WallsLeftAfterFirstWall, rivalWallsLeft);
    }

    [Fact]
    public void WallPlaced_RivalPlacedWallWithClock_TakesServerClock()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.SecondTurnOrder);
        WallPlacedEventArgs rivalWall = CreateRivalFirstWallWithClock(_fourMinutes);

        _matchClient.RaiseWallPlaced(rivalWall);

        TimeSpan remainingClock = viewModel.GetRemainingClock(Match.FirstTurnOrder);
        Assert.Equal(_fourMinutes, remainingClock);
    }

    [Fact]
    public void WallPlaced_RivalPlacedWall_GivesTurnToOwnPawn()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.SecondTurnOrder);
        WallPlacedEventArgs rivalWall = CreateRivalFirstWall(CenterGroove);

        _matchClient.RaiseWallPlaced(rivalWall);

        Assert.Equal(Match.SecondTurnOrder, viewModel.CurrentTurnOrder);
    }

    [Fact]
    public async Task SelectSquare_WallAheadOfOwnPawn_ExcludesSquareBehindWall()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.SecondTurnOrder);
        WallPlacedEventArgs rivalWall = CreateRivalFirstWall(GrooveAheadOfSecondPawn);
        _matchClient.RaiseWallPlaced(rivalWall);

        await viewModel.SelectSquare(_secondStart);

        Assert.DoesNotContain(_secondForward, viewModel.ReachableSquares);
    }

    [Fact]
    public async Task PlaceWall_OwnTurn_SendsWallWithNextMoveNumber()
    {
        var expectedWall = new ChosenWall
        {
            MatchId = JoinedMatchSampleFactory.MatchId,
            MoveNumber = Match.FirstMoveNumber,
            Groove = CenterGroove,
            Orientation = PlacedWallOrientation.Horizontal,
        };
        MatchPlayViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);

        await viewModel.PlaceWall(_centerWall);

        Assert.Equal(expectedWall, _matchClient.LastWall);
    }

    [Fact]
    public async Task PlaceWall_RivalTurn_SendsNothing()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.SecondTurnOrder);

        await viewModel.PlaceWall(_centerWall);

        Assert.Null(_matchClient.LastWall);
    }

    [Fact]
    public async Task PlaceWall_GrooveTaken_ShowsGrooveTaken()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);
        _matchClient.WallFailure = CreateIllegalWall(WallPlacementRejection.GrooveTaken, blockedTurnOrder: null);

        await viewModel.PlaceWall(_centerWall);

        Assert.Equal(Strings.MatchWallGrooveTaken, viewModel.NoticeText);
    }

    [Fact]
    public async Task PlaceWall_WouldBlockRival_NamesRival()
    {
        string expectedText = string.Format(
            CultureInfo.CurrentCulture,
            Strings.MatchWallWouldBlockFormat,
            JoinedMatchSampleFactory.RivalNickname);
        MatchPlayViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);
        _matchClient.WallFailure = CreateIllegalWall(WallPlacementRejection.WouldBlockPlayer, Match.SecondTurnOrder);

        await viewModel.PlaceWall(_centerWall);

        Assert.Equal(expectedText, viewModel.NoticeText);
    }

    [Fact]
    public async Task PlaceWall_SentBeforeWallPlaced_BlocksNextWall()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);

        await viewModel.PlaceWall(_centerWall);

        bool canPlaceWall = viewModel.CanPlaceWall();
        Assert.False(canPlaceWall);
    }

    [Fact]
    public async Task WallPlaced_OwnWallSent_StopsSending()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);
        WallPlacedEventArgs ownWall = WallPlacedSampleFactory.CreateFirstWall(
            JoinedMatchSampleFactory.OwnNickname,
            CenterGroove);
        await viewModel.PlaceWall(_centerWall);

        _matchClient.RaiseWallPlaced(ownWall);

        Assert.False(viewModel.IsSending);
    }

    [Fact]
    public async Task ClockTick_NoWallPlacedNotification_StopsSending()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);
        await viewModel.PlaceWall(_centerWall);

        _timeProvider.Advance(_moveNotificationWait);

        Assert.False(viewModel.IsSending);
    }

    [Fact]
    public void Dispose_Subscribed_StopsListeningToPawnMoves()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);

        viewModel.Dispose();

        bool hasSubscribers = _matchClient.HasPawnMovedSubscribers();
        Assert.False(hasSubscribers);
    }

    [Fact]
    public void Dispose_Subscribed_StopsListeningToWalls()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);
        viewModel.Dispose();

        _matchClient.RaiseWallPlaced(CreateRivalFirstWall(CenterGroove));

        Assert.Empty(viewModel.Walls);
    }

    [Fact]
    public void Dispose_Subscribed_StopsListeningToDepartures()
    {
        MatchPlayViewModel viewModel = CreateFourPlayerViewModel();
        viewModel.Dispose();

        _matchClient.RaiseParticipationEnded(MatchEndSampleFactory.CreateFirstTurnDeparture(Match.FirstMoveNumber));

        Assert.True(viewModel.Pawns.ContainsKey(Match.FirstTurnOrder));
    }

    [Fact]
    public void Dispose_Subscribed_StopsListeningToTheEnd()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);
        viewModel.Dispose();

        _matchClient.RaiseMatchEnded(MatchEndSampleFactory.CreateRivalAbandonment(Match.FirstTurnOrder));

        Assert.False(viewModel.IsMatchOver);
    }

    [Fact]
    public async Task SelectSquare_MoveOnItsWay_IsSending()
    {
        MatchPlayViewModel viewModel = await CreateViewModelWithSelectedPawn();
        bool wasSending = false;
        _matchClient.MoveStarted = () => wasSending = viewModel.IsSending;

        await viewModel.SelectSquare(_forward);

        Assert.True(wasSending);
    }

    [Fact]
    public async Task SelectSquare_ServerUnreachable_LetsThePlayerMoveAgain()
    {
        MatchPlayViewModel viewModel = await CreateViewModelWithSelectedPawn();
        _matchClient.MoveFailure = new ServerUnreachableException();

        await viewModel.SelectSquare(_forward);

        Assert.False(viewModel.IsBusy);
    }

    [Fact]
    public async Task SelectSquare_OldNotice_RemovesIt()
    {
        MatchPlayViewModel viewModel = await CreateViewModelWithSelectedPawn();
        await viewModel.SelectSquare(_twoSquaresForward);

        await viewModel.SelectSquare(_firstStart);

        Assert.False(viewModel.HasNotice);
    }

    [Fact]
    public async Task PlaceWall_OldNotice_RemovesIt()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);
        _matchClient.WallFailure = new ServerUnreachableException();
        await viewModel.PlaceWall(_centerWall);
        _matchClient.WallFailure = null;

        await viewModel.PlaceWall(_centerWall);

        Assert.False(viewModel.HasNotice);
    }

    [Fact]
    public void PawnMoved_RivalTookTheirTime_KeepsTheOwnClockFull()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.SecondTurnOrder);
        _timeProvider.Advance(MatchClockPolicy.OpeningDelay + _halfMinute);

        _matchClient.RaisePawnMoved(CreateRivalFirstMoveWithClock(_fourAndAHalfMinutes));

        TimeSpan remainingClock = viewModel.GetRemainingClock(Match.SecondTurnOrder);
        Assert.Equal(_fiveMinutes, remainingClock);
    }

    [Fact]
    public void PawnMoved_WithoutServerClock_TakesOffTheTimeTheRivalSpent()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.SecondTurnOrder);
        _timeProvider.Advance(MatchClockPolicy.OpeningDelay + _halfMinute);

        _matchClient.RaisePawnMoved(CreateRivalFirstMove(JoinedMatchSampleFactory.MatchId));

        TimeSpan remainingClock = viewModel.GetRemainingClock(Match.FirstTurnOrder);
        Assert.Equal(_fourAndAHalfMinutes, remainingClock);
    }

    [Fact]
    public void PawnMoved_SquareOffTheBoard_KeepsTheRivalPawn()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.SecondTurnOrder);
        PawnMovedEventArgs unreadableMove = PawnMovedSampleFactory.CreateFirstMove(
            JoinedMatchSampleFactory.MatchId,
            JoinedMatchSampleFactory.RivalNickname,
            UnreadableSquare);

        _matchClient.RaisePawnMoved(unreadableMove);

        Assert.Equal(_firstStart, viewModel.Pawns[Match.FirstTurnOrder]);
    }

    [Fact]
    public void ApplyRejoinedMatch_OnlyAnUnreadableWall_MarksNoWall()
    {
        JoinedMatch joinedMatch = JoinedMatchSampleFactory.CreateWithOwnTurnOrder(Match.SecondTurnOrder);
        MatchPlayViewModel viewModel = CreateViewModel(joinedMatch);
        RejoinedMatch state = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(joinedMatch);
        RejoinedMove unreadableWall = state.Moves[0] with { Groove = UnreadableSquare };

        viewModel.ApplyRejoinedMatch(state with { Moves = [unreadableWall] });

        Assert.Null(viewModel.NewestWall);
    }

    [Fact]
    public void ApplyRejoinedMatch_OwnPlayHadEnded_EndsOwnPlay()
    {
        JoinedMatch joinedMatch = JoinedMatchSampleFactory.CreateWithOwnTurnOrder(Match.SecondTurnOrder);
        MatchPlayViewModel viewModel = CreateViewModel(joinedMatch);
        RejoinedMatch openMatch = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(joinedMatch);
        ParticipationEndedEventArgs departure = MatchEndSampleFactory.CreateDeparture(
            JoinedMatchSampleFactory.MatchId,
            Match.SecondTurnOrder,
            EndedMatchReason.Abandonment);

        viewModel.ApplyRejoinedMatch(openMatch with { OwnDeparture = departure });

        Assert.True(viewModel.IsMatchOver);
    }

    [Fact]
    public void ApplyRejoinedMatch_AfterAPawnMove_StopsMarkingTheSquare()
    {
        JoinedMatch joinedMatch = JoinedMatchSampleFactory.CreateWithOwnTurnOrder(Match.SecondTurnOrder);
        MatchPlayViewModel viewModel = CreateViewModel(joinedMatch);
        _matchClient.RaisePawnMoved(CreateRivalFirstMove(JoinedMatchSampleFactory.MatchId));

        viewModel.ApplyRejoinedMatch(RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(joinedMatch));

        Assert.Null(viewModel.VacatedSquare);
    }

    [Fact]
    public void GetRemainingClock_DuringOpening_KeepsFullClock()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);

        _timeProvider.Advance(_partOfOpening);

        TimeSpan remainingClock = viewModel.GetRemainingClock(Match.FirstTurnOrder);
        Assert.Equal(_fiveMinutes, remainingClock);
    }

    [Fact]
    public void GetRemainingClock_OneMinuteAfterOpening_CountsTheMinuteDown()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);

        _timeProvider.Advance(MatchClockPolicy.OpeningDelay + _oneMinute);

        TimeSpan remainingClock = viewModel.GetRemainingClock(Match.FirstTurnOrder);
        Assert.Equal(_fourMinutes, remainingClock);
    }

    [Fact]
    public void GetRemainingClock_PlayerWithoutTurn_KeepsFullClock()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);

        _timeProvider.Advance(MatchClockPolicy.OpeningDelay + _oneMinute);

        TimeSpan remainingClock = viewModel.GetRemainingClock(Match.SecondTurnOrder);
        Assert.Equal(_fiveMinutes, remainingClock);
    }

    [Fact]
    public void GetRemainingClock_PastTheClock_StopsAtZero()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);

        _timeProvider.Advance(_tenMinutes);

        TimeSpan remainingClock = viewModel.GetRemainingClock(Match.FirstTurnOrder);
        Assert.Equal(TimeSpan.Zero, remainingClock);
    }

    [Fact]
    public void PawnMoved_RivalMovedWithClock_TakesServerClock()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.SecondTurnOrder);
        PawnMovedEventArgs rivalMove = CreateRivalFirstMoveWithClock(_fourMinutes);

        _matchClient.RaisePawnMoved(rivalMove);

        TimeSpan remainingClock = viewModel.GetRemainingClock(Match.FirstTurnOrder);
        Assert.Equal(_fourMinutes, remainingClock);
    }

    [Fact]
    public void PawnMoved_RivalMoved_StartsOwnClock()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.SecondTurnOrder);
        _timeProvider.Advance(MatchClockPolicy.OpeningDelay);
        PawnMovedEventArgs rivalMove = CreateRivalFirstMoveWithClock(_fourMinutes);
        _matchClient.RaisePawnMoved(rivalMove);

        _timeProvider.Advance(_halfMinute);

        TimeSpan remainingClock = viewModel.GetRemainingClock(Match.SecondTurnOrder);
        Assert.Equal(_fourAndAHalfMinutes, remainingClock);
    }

    [Fact]
    public void MatchEnded_TurnRunning_StopsTheClock()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);
        _timeProvider.Advance(MatchClockPolicy.OpeningDelay + _oneMinute);
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateRivalAbandonment(Match.FirstTurnOrder);
        _matchClient.RaiseMatchEnded(matchEnd);

        _timeProvider.Advance(_oneMinute);

        TimeSpan remainingClock = viewModel.GetRemainingClock(Match.FirstTurnOrder);
        Assert.Equal(_fourMinutes, remainingClock);
    }

    [Fact]
    public void ClockTick_TimerFires_RaisesClockTicked()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);
        bool hasTicked = false;
        viewModel.ClockTicked += (_, _) => hasTicked = true;

        _timeProvider.Advance(_partOfOpening);

        Assert.True(hasTicked);
    }

    [Fact]
    public void ApplyRejoinedMatch_RivalMovedAway_PlacesTheRivalPawn()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);
        JoinedMatch joinedMatch = JoinedMatchSampleFactory.CreateWithOwnTurnOrder(Match.FirstTurnOrder);
        RejoinedMatch rejoinedMatch = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(joinedMatch);

        viewModel.ApplyRejoinedMatch(rejoinedMatch);

        Assert.Equal(_secondForward, viewModel.Pawns[Match.SecondTurnOrder]);
    }

    [Fact]
    public void ApplyRejoinedMatch_RivalPlacedWall_AddsTheWall()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);
        JoinedMatch joinedMatch = JoinedMatchSampleFactory.CreateWithOwnTurnOrder(Match.FirstTurnOrder);
        RejoinedMatch rejoinedMatch = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(joinedMatch);

        viewModel.ApplyRejoinedMatch(rejoinedMatch);

        Assert.Equal(_centerWall, viewModel.Walls.Single());
    }

    [Fact]
    public void ApplyRejoinedMatch_ServerState_TakesTheNextMoveNumber()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);
        JoinedMatch joinedMatch = JoinedMatchSampleFactory.CreateWithOwnTurnOrder(Match.FirstTurnOrder);
        RejoinedMatch rejoinedMatch = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(joinedMatch);

        viewModel.ApplyRejoinedMatch(rejoinedMatch);

        Assert.Equal(RejoinedMatchSampleFactory.NextMoveNumberAfterTwoMoves, viewModel.NextMoveNumber);
    }

    [Fact]
    public void ApplyRejoinedMatch_ServerState_TakesTheRivalClock()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);
        JoinedMatch joinedMatch = JoinedMatchSampleFactory.CreateWithOwnTurnOrder(Match.FirstTurnOrder);
        RejoinedMatch rejoinedMatch = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(joinedMatch);

        viewModel.ApplyRejoinedMatch(rejoinedMatch);

        TimeSpan remainingClock = viewModel.GetRemainingClock(Match.SecondTurnOrder);
        Assert.Equal(_fourMinutes, remainingClock);
    }

    [Fact]
    public async Task SelectSquare_Offline_ListsNoSquares()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);
        viewModel.GoOffline();

        await viewModel.SelectSquare(_firstStart);

        Assert.Empty(viewModel.ReachableSquares);
    }

    [Fact]
    public void PawnMoved_RivalMoved_MarksTheSquareTheyLeft()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.SecondTurnOrder);

        _matchClient.RaisePawnMoved(CreateRivalFirstMove(JoinedMatchSampleFactory.MatchId));

        Assert.Equal(_firstStart, viewModel.VacatedSquare);
    }

    [Fact]
    public void WallPlaced_RivalPlacedWall_MarksTheWall()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.SecondTurnOrder);

        _matchClient.RaiseWallPlaced(CreateRivalFirstWall(CenterGroove));

        Assert.Equal(_centerWall, viewModel.NewestWall);
    }

    [Fact]
    public void ApplyRejoinedMatch_LastMoveWasAPawn_MarksNoWall()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);
        JoinedMatch joinedMatch = JoinedMatchSampleFactory.CreateWithOwnTurnOrder(Match.FirstTurnOrder);

        viewModel.ApplyRejoinedMatch(RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(joinedMatch));

        Assert.Null(viewModel.NewestWall);
    }

    [Fact]
    public void ApplyRejoinedMatch_LastMoveWasAWall_MarksTheWall()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);
        JoinedMatch joinedMatch = JoinedMatchSampleFactory.CreateWithOwnTurnOrder(Match.FirstTurnOrder);
        RejoinedMatch rejoinedMatch = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(joinedMatch);
        RejoinedMatch endedInWall = rejoinedMatch with { Moves = [rejoinedMatch.Moves[0]] };

        viewModel.ApplyRejoinedMatch(endedInWall);

        Assert.Equal(_centerWall, viewModel.NewestWall);
    }

    [Fact]
    public void WallPlaced_AfterAPawnMove_StopsMarkingTheSquare()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.SecondTurnOrder);
        _matchClient.RaisePawnMoved(CreateRivalFirstMove(JoinedMatchSampleFactory.MatchId));

        _matchClient.RaiseWallPlaced(CreateOwnSecondWall());

        Assert.Null(viewModel.VacatedSquare);
    }

    [Fact]
    public void PawnMoved_AfterAWall_StopsMarkingTheWall()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.SecondTurnOrder);
        _matchClient.RaiseWallPlaced(CreateRivalFirstWall(CenterGroove));

        _matchClient.RaisePawnMoved(CreateOwnSecondMove());

        Assert.Null(viewModel.NewestWall);
    }

    private static WallPlacedEventArgs CreateOwnSecondWall()
    {
        return new WallPlacedEventArgs
        {
            MatchId = JoinedMatchSampleFactory.MatchId,
            PlacerNickname = JoinedMatchSampleFactory.OwnNickname,
            Groove = CenterGroove,
            Orientation = PlacedWallOrientation.Horizontal,
            RemainingWalls = WallPlacedSampleFactory.WallsLeftAfterFirstWall,
            NextTurnOrder = Match.FirstTurnOrder,
            NextMoveNumber = ThirdMoveNumber,
            RemainingClockMilliseconds = null,
        };
    }

    private static PawnMovedEventArgs CreateOwnSecondMove()
    {
        return new PawnMovedEventArgs
        {
            MatchId = JoinedMatchSampleFactory.MatchId,
            MoverNickname = JoinedMatchSampleFactory.OwnNickname,
            ToSquare = SecondForwardSquare,
            NextTurnOrder = Match.FirstTurnOrder,
            NextMoveNumber = ThirdMoveNumber,
            RemainingClockMilliseconds = null,
        };
    }

    private static void DisposeViewModel(MatchPlayViewModel viewModel)
    {
        viewModel.Dispose();
    }

    private async Task<MatchPlayViewModel> CreateViewModelWithSelectedPawn()
    {
        MatchPlayViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);
        await viewModel.SelectSquare(_firstStart);
        return viewModel;
    }

    private MatchPlayViewModel CreateFourPlayerViewModel()
    {
        JoinedMatch fourPlayerMatch = JoinedMatchSampleFactory.CreateFourPlayerWithOwnThirdTurn();
        return CreateViewModel(fourPlayerMatch);
    }

    private MatchPlayViewModel CreateViewModel(byte ownTurnOrder)
    {
        JoinedMatch joinedMatch = JoinedMatchSampleFactory.CreateWithOwnTurnOrder(ownTurnOrder);
        return CreateViewModel(joinedMatch);
    }

    private MatchPlayViewModel CreateViewModel(JoinedMatch joinedMatch)
    {
        Func<MatchPlayViewModel> createViewModel = () => new MatchPlayViewModel(
            joinedMatch,
            _matchClient,
            _timeProvider);
        MatchPlayViewModel viewModel = InlineUiContext.CreateViewModel(createViewModel);
        _viewModels.Add(viewModel);
        return viewModel;
    }

    private static PawnMovedEventArgs CreateRivalFirstMove(int matchId)
    {
        return PawnMovedSampleFactory.CreateFirstMove(matchId, JoinedMatchSampleFactory.RivalNickname, ForwardSquare);
    }

    private static PawnMovedEventArgs CreateRivalFirstMoveWithClock(TimeSpan remainingClock)
    {
        int remainingMilliseconds = (int)remainingClock.TotalMilliseconds;
        return new PawnMovedEventArgs
        {
            MatchId = JoinedMatchSampleFactory.MatchId,
            MoverNickname = JoinedMatchSampleFactory.RivalNickname,
            ToSquare = ForwardSquare,
            NextTurnOrder = Match.SecondTurnOrder,
            NextMoveNumber = PawnMovedSampleFactory.SecondMoveNumber,
            RemainingClockMilliseconds = remainingMilliseconds,
        };
    }

    private static WallPlacedEventArgs CreateRivalFirstWallWithClock(TimeSpan remainingClock)
    {
        int remainingMilliseconds = (int)remainingClock.TotalMilliseconds;
        return new WallPlacedEventArgs
        {
            MatchId = JoinedMatchSampleFactory.MatchId,
            PlacerNickname = JoinedMatchSampleFactory.RivalNickname,
            Groove = CenterGroove,
            Orientation = PlacedWallOrientation.Horizontal,
            RemainingWalls = WallPlacedSampleFactory.WallsLeftAfterFirstWall,
            NextTurnOrder = Match.SecondTurnOrder,
            NextMoveNumber = PawnMovedSampleFactory.SecondMoveNumber,
            RemainingClockMilliseconds = remainingMilliseconds,
        };
    }

    private static WallPlacedEventArgs CreateRivalFirstWall(string groove)
    {
        return WallPlacedSampleFactory.CreateFirstWall(JoinedMatchSampleFactory.RivalNickname, groove);
    }

    private static IllegalWallException CreateIllegalWall(WallPlacementRejection rejection, byte? blockedTurnOrder)
    {
        var cause = new InvalidOperationException();
        return new IllegalWallException(rejection, blockedTurnOrder, cause);
    }
}
