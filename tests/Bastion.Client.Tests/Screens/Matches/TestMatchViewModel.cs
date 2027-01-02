using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Matches.Closure;
using Bastion.Client.Networking.Matches.Connection;
using Bastion.Client.Networking.Notifications.Matches;
using Bastion.Client.Screens.Matches;
using Bastion.Client.Screens.Matches.Abandonment;
using Bastion.Client.Screens.Matches.Connection;
using Bastion.Client.Screens.Matches.Draws;
using Bastion.Client.Tests.Fakes;
using Bastion.Domain.Matches;
using Bastion.Domain.Matches.Boards;
using Xunit;

namespace Bastion.Client.Tests.Screens.Matches;

public sealed class TestMatchViewModel : IDisposable
{
    private const int ClassicCenterColumnIndex = 4;
    private const int FirstRowIndex = 0;
    private const int SecondRowIndex = 1;
    private const string SecondRowSquare = "e2";
    private const string CenterGroove = "e4";
    private const int ClassicLastRowIndex = 8;
    private const string FiveMinuteClockText = "5:00";
    private const string FourMinuteClockText = "4:00";
    private const int FourPlayers = 4;
    private const int FirstPlayerIndex = 0;
    private const int SecondPlayerIndex = 1;
    private const int FourthPlayerIndex = 3;

    private static readonly BoardCoordinates _rivalForward = new(ClassicCenterColumnIndex, SecondRowIndex);
    private static readonly BoardPawn _movedRivalPawn = new(_rivalForward, PawnSymbol.Blue);

    private static readonly PawnSymbol[] _symbolsWithoutFourthPlayer =
    [
        PawnSymbol.Blue,
        PawnSymbol.Red,
        PawnSymbol.Green,
    ];

    private static readonly DateTimeOffset _startedAt = new(2026, 11, 15, 18, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan _untilThirtySecondsLeft = MatchClockPolicy.OpeningDelay + TimeSpan.FromSeconds(270);
    private static readonly TimeSpan _oneMinuteAfterOpening = MatchClockPolicy.OpeningDelay + TimeSpan.FromMinutes(1);

    private readonly FakeMatchClient _matchClient = new();
    private readonly FakeNotificationClient _notificationClient = new();
    private readonly ManualTimeProvider _timeProvider = new(_startedAt);
    private readonly List<IDisposable> _createdViewModels = [];

    public void Dispose()
    {
        _createdViewModels.ForEach(DisposeViewModel);
    }

    [Fact]
    public void Constructor_RivalListedFirst_OrdersPlayersByTurnOrder()
    {
        MatchViewModelParts parts = CreateParts(Match.FirstTurnOrder);
        byte[] expectedTurnOrders = [Match.FirstTurnOrder, Match.SecondTurnOrder];

        using var viewModel = new MatchViewModel(parts.JoinedMatch, parts.Abandonment, parts.MatchPlay, _timeProvider);

        IEnumerable<byte> turnOrders = viewModel.Players.Select(player => player.TurnOrder);
        Assert.Equal(expectedTurnOrders, turnOrders);
    }

    [Fact]
    public void Constructor_RivalListedFirst_MarksOwnPlayer()
    {
        MatchViewModelParts parts = CreateParts(Match.FirstTurnOrder);

        using var viewModel = new MatchViewModel(parts.JoinedMatch, parts.Abandonment, parts.MatchPlay, _timeProvider);

        MatchPlayerViewModel ownPlayer = viewModel.Players.Single(player => player.IsOwn);
        Assert.Equal(JoinedMatchSampleFactory.OwnNickname, ownPlayer.Nickname);
    }

    [Fact]
    public void Constructor_OwnSecondTurnOrder_KeepsOwnTurnOrder()
    {
        MatchViewModelParts parts = CreateParts(Match.SecondTurnOrder);

        using var viewModel = new MatchViewModel(parts.JoinedMatch, parts.Abandonment, parts.MatchPlay, _timeProvider);

        Assert.Equal(Match.SecondTurnOrder, viewModel.OwnTurnOrder);
    }

    [Fact]
    public void Constructor_OwnFirstTurnOrder_ShowsOwnTurn()
    {
        MatchViewModelParts parts = CreateParts(Match.FirstTurnOrder);

        using var viewModel = new MatchViewModel(parts.JoinedMatch, parts.Abandonment, parts.MatchPlay, _timeProvider);

        Assert.Equal(Strings.MatchYourTurn, viewModel.TurnText);
    }

    [Fact]
    public void Constructor_OwnSecondTurnOrder_ShowsRivalTurn()
    {
        MatchViewModelParts parts = CreateParts(Match.SecondTurnOrder);

        using var viewModel = new MatchViewModel(parts.JoinedMatch, parts.Abandonment, parts.MatchPlay, _timeProvider);

        Assert.Equal(Strings.MatchRivalTurn, viewModel.TurnText);
    }

    [Fact]
    public void Constructor_FirstTurnOrderPlayer_HasTurn()
    {
        MatchViewModelParts parts = CreateParts(Match.SecondTurnOrder);

        using var viewModel = new MatchViewModel(parts.JoinedMatch, parts.Abandonment, parts.MatchPlay, _timeProvider);

        MatchPlayerViewModel firstPlayer = viewModel.Players[FirstPlayerIndex];
        Assert.True(firstPlayer.HasTurn);
    }

    [Fact]
    public void PawnMoved_RivalMoved_ShowsOwnTurn()
    {
        MatchViewModel viewModel = CreateViewModel(Match.SecondTurnOrder);
        PawnMovedEventArgs rivalMove = CreateRivalFirstMove();

        _matchClient.RaisePawnMoved(rivalMove);

        Assert.Equal(Strings.MatchYourTurn, viewModel.TurnText);
    }

    [Fact]
    public void PawnMoved_RivalMoved_GivesTurnHighlightToOwnRow()
    {
        MatchViewModel viewModel = CreateViewModel(Match.SecondTurnOrder);
        PawnMovedEventArgs rivalMove = CreateRivalFirstMove();

        _matchClient.RaisePawnMoved(rivalMove);

        MatchPlayerViewModel ownPlayer = viewModel.Players[SecondPlayerIndex];
        Assert.True(ownPlayer.HasTurn);
    }

    [Fact]
    public void PawnMoved_RivalMoved_MovesRivalPawn()
    {
        MatchViewModel viewModel = CreateViewModel(Match.SecondTurnOrder);
        PawnMovedEventArgs rivalMove = CreateRivalFirstMove();

        _matchClient.RaisePawnMoved(rivalMove);

        Assert.Contains(_movedRivalPawn, viewModel.Pawns);
    }

    [Fact]
    public void Constructor_RivalMovedDuringVersus_StartsWithMovedPawn()
    {
        MatchViewModelParts parts = CreateParts(Match.SecondTurnOrder);
        PawnMovedEventArgs rivalMove = CreateRivalFirstMove();
        _matchClient.RaisePawnMoved(rivalMove);

        using var viewModel = new MatchViewModel(parts.JoinedMatch, parts.Abandonment, parts.MatchPlay, _timeProvider);

        Assert.Contains(_movedRivalPawn, viewModel.Pawns);
    }

    [Fact]
    public void WallPlaced_RivalPlacedWall_ShowsRivalWallsLeft()
    {
        string expectedText = string.Format(
            CultureInfo.CurrentCulture,
            Strings.MatchWallsFormat,
            WallPlacedSampleFactory.WallsLeftAfterFirstWall);
        MatchViewModel viewModel = CreateViewModel(Match.SecondTurnOrder);
        WallPlacedEventArgs rivalWall = WallPlacedSampleFactory.CreateFirstWall(
            JoinedMatchSampleFactory.RivalNickname,
            CenterGroove);

        _matchClient.RaiseWallPlaced(rivalWall);

        MatchPlayerViewModel rivalPlayer = viewModel.Players[FirstPlayerIndex];
        Assert.Equal(expectedText, rivalPlayer.WallsText);
    }

    [Fact]
    public void MatchEnded_OwnPawnReachedGoal_ShowsOwnWin()
    {
        MatchViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateOwnGoalWin(Match.FirstTurnOrder);

        _matchClient.RaiseMatchEnded(matchEnd);

        Assert.Equal(Strings.MatchYouWon, viewModel.TurnText);
    }

    [Fact]
    public void MatchEnded_RivalReachedGoal_ShowsRivalWin()
    {
        string expectedText = string.Format(
            CultureInfo.CurrentCulture,
            Strings.MatchPlayerWonFormat,
            JoinedMatchSampleFactory.RivalNickname);
        MatchViewModel viewModel = CreateViewModel(Match.SecondTurnOrder);
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateRivalGoalWin(Match.SecondTurnOrder);

        _matchClient.RaiseMatchEnded(matchEnd);

        Assert.Equal(expectedText, viewModel.TurnText);
    }

    [Fact]
    public void Constructor_ClassicBoard_PlacesPawnsOnStartingCoordinates()
    {
        var blueStart = new BoardCoordinates(ClassicCenterColumnIndex, FirstRowIndex);
        var redStart = new BoardCoordinates(ClassicCenterColumnIndex, ClassicLastRowIndex);
        var bluePawn = new BoardPawn(blueStart, PawnSymbol.Blue);
        var redPawn = new BoardPawn(redStart, PawnSymbol.Red);
        BoardPawn[] expectedPawns = [bluePawn, redPawn];
        MatchViewModelParts parts = CreateParts(Match.FirstTurnOrder);

        using var viewModel = new MatchViewModel(parts.JoinedMatch, parts.Abandonment, parts.MatchPlay, _timeProvider);

        Assert.Equal(expectedPawns, viewModel.Pawns);
    }

    [Fact]
    public void Constructor_ClassicFormat_ShowsWallsPerPlayer()
    {
        string expectedText = string.Format(
            CultureInfo.CurrentCulture,
            Strings.MatchWallsFormat,
            JoinedMatchSampleFactory.WallsPerPlayer);
        MatchViewModelParts parts = CreateParts(Match.FirstTurnOrder);

        using var viewModel = new MatchViewModel(parts.JoinedMatch, parts.Abandonment, parts.MatchPlay, _timeProvider);

        MatchPlayerViewModel firstPlayer = viewModel.Players[FirstPlayerIndex];
        Assert.Equal(expectedText, firstPlayer.WallsText);
    }

    [Fact]
    public void Constructor_FiveMinuteClock_ShowsFullClock()
    {
        MatchViewModelParts parts = CreateParts(Match.FirstTurnOrder);

        using var viewModel = new MatchViewModel(parts.JoinedMatch, parts.Abandonment, parts.MatchPlay, _timeProvider);

        MatchPlayerViewModel firstPlayer = viewModel.Players[FirstPlayerIndex];
        Assert.Equal(FiveMinuteClockText, firstPlayer.ClockText);
    }

    [Fact]
    public void Constructor_FourPlayersOwnThirdTurn_ShowsFirstPlayerTurn()
    {
        string expectedText = string.Format(
            CultureInfo.CurrentCulture,
            Strings.MatchPlayerTurnFormat,
            JoinedMatchSampleFactory.RivalNickname);
        MatchViewModelParts parts = CreateFourPlayerParts();

        using var viewModel = new MatchViewModel(parts.JoinedMatch, parts.Abandonment, parts.MatchPlay, _timeProvider);

        Assert.Equal(expectedText, viewModel.TurnText);
    }

    [Fact]
    public void Constructor_FourPlayers_PlacesFourPawns()
    {
        MatchViewModelParts parts = CreateFourPlayerParts();

        using var viewModel = new MatchViewModel(parts.JoinedMatch, parts.Abandonment, parts.MatchPlay, _timeProvider);

        Assert.Equal(FourPlayers, viewModel.Pawns.Count);
    }

    [Fact]
    public void ParticipationEnded_PlayerLeft_RemovesPawnOfLeftPlayer()
    {
        MatchViewModel viewModel = CreateFourPlayerViewModel();

        RaiseFourthPlayerDeparture(EndedMatchReason.Abandonment);

        IEnumerable<PawnSymbol> symbols = viewModel.Pawns.Select(pawn => pawn.Symbol);
        Assert.Equal(_symbolsWithoutFourthPlayer, symbols);
    }

    [Fact]
    public void ParticipationEnded_PlayerLeft_MarksLeftPlayerRow()
    {
        MatchViewModel viewModel = CreateFourPlayerViewModel();

        RaiseFourthPlayerDeparture(EndedMatchReason.Abandonment);

        MatchPlayerViewModel fourthPlayer = viewModel.Players[FourthPlayerIndex];
        Assert.Equal(Strings.MatchPlayerLeft, fourthPlayer.DetailText);
    }

    [Fact]
    public void ParticipationEnded_PlayerReachedGoal_MarksPlayerRowAtGoal()
    {
        MatchViewModel viewModel = CreateFourPlayerViewModel();

        RaiseFourthPlayerDeparture(EndedMatchReason.Goal);

        MatchPlayerViewModel fourthPlayer = viewModel.Players[FourthPlayerIndex];
        Assert.Equal(Strings.MatchPlayerAtGoal, fourthPlayer.DetailText);
    }

    [Fact]
    public void ParticipationEnded_PlayerRanOutOfTime_MarksPlayerRowOutOfTime()
    {
        MatchViewModel viewModel = CreateFourPlayerViewModel();

        RaiseFourthPlayerDeparture(EndedMatchReason.Timeout);

        MatchPlayerViewModel fourthPlayer = viewModel.Players[FourthPlayerIndex];
        Assert.Equal(Strings.MatchPlayerRanOutOfTime, fourthPlayer.DetailText);
    }

    [Fact]
    public void Constructor_PlayerLeftDuringVersus_StartsWithoutLeftPawn()
    {
        MatchViewModelParts parts = CreateFourPlayerParts();
        RaiseFourthPlayerDeparture(EndedMatchReason.Abandonment);

        using var viewModel = new MatchViewModel(parts.JoinedMatch, parts.Abandonment, parts.MatchPlay, _timeProvider);

        IEnumerable<PawnSymbol> symbols = viewModel.Pawns.Select(pawn => pawn.Symbol);
        Assert.Equal(_symbolsWithoutFourthPlayer, symbols);
    }

    private static void DisposeViewModel(IDisposable viewModel)
    {
        viewModel.Dispose();
    }

    [Fact]
    public void Constructor_MatchStarted_KeepsOwnPlayInProgress()
    {
        MatchViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);

        Assert.True(viewModel.IsOwnPlayInProgress);
    }

    [Fact]
    public void MatchEnded_OwnPawnReachedGoal_EndsOwnPlay()
    {
        MatchViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);
        MatchEndedEventArgs matchEnd = MatchEndSampleFactory.CreateOwnGoalWin(Match.FirstTurnOrder);

        _matchClient.RaiseMatchEnded(matchEnd);

        Assert.False(viewModel.IsOwnPlayInProgress);
    }

    [Fact]
    public void MatchTakenOver_MatchInProgress_LeavesOwnPlayToTheOtherDevice()
    {
        MatchViewModelParts parts = CreateParts(Match.FirstTurnOrder);
        MatchViewModel viewModel = CreateRegisteredViewModel(parts);
        MatchConnectionViewModel connection = CreateConnection(parts);
        viewModel.FollowConnection(connection);

        _matchClient.RaiseMatchTakenOver();

        Assert.False(viewModel.IsOwnPlayInProgress);
    }

    [Fact]
    public void Disconnected_MatchInProgress_LeavesNothingToAbandon()
    {
        MatchViewModelParts parts = CreateParts(Match.FirstTurnOrder);
        MatchViewModel viewModel = CreateRegisteredViewModel(parts);
        viewModel.FollowConnection(CreateConnection(parts));

        _notificationClient.RaiseDisconnected();

        Assert.False(viewModel.IsOwnPlayInProgress);
    }

    [Fact]
    public void FollowConnection_PlayingHere_KeepsOwnPlayInProgress()
    {
        MatchViewModelParts parts = CreateParts(Match.FirstTurnOrder);
        MatchViewModel viewModel = CreateRegisteredViewModel(parts);
        MatchConnectionViewModel connection = CreateConnection(parts);

        viewModel.FollowConnection(connection);

        Assert.True(viewModel.IsOwnPlayInProgress);
    }

    [Fact]
    public void ParticipationEnded_OwnDeparture_EndsOwnPlay()
    {
        MatchViewModel viewModel = CreateFourPlayerViewModel();
        ParticipationEndedEventArgs ownDeparture = MatchEndSampleFactory.CreateDeparture(
            JoinedMatchSampleFactory.MatchId,
            Match.ThirdTurnOrder,
            EndedMatchReason.Disconnection);

        _matchClient.RaiseParticipationEnded(ownDeparture);

        Assert.False(viewModel.IsOwnPlayInProgress);
    }

    [Theory]
    [InlineData(EndedMatchReason.Goal)]
    [InlineData(EndedMatchReason.Disconnection)]
    public void Rejoined_RivalFinishedWhileAway_ShowsWhy(EndedMatchReason endReason)
    {
        MatchViewModelParts parts = CreateParts(Match.FirstTurnOrder);
        MatchViewModel viewModel = CreateRegisteredViewModel(parts);
        string expectedText = DescribeDeparture(endReason);

        parts.MatchPlay.ApplyRejoinedMatch(CreateRejoinedMatch(parts, endReason));

        Assert.Equal((true, expectedText), SummarizeRival(viewModel));
    }

    [Fact]
    public void Rejoined_RivalStillPlaying_KeepsTheRival()
    {
        MatchViewModelParts parts = CreateParts(Match.FirstTurnOrder);
        MatchViewModel viewModel = CreateRegisteredViewModel(parts);

        parts.MatchPlay.ApplyRejoinedMatch(RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(parts.JoinedMatch));

        Assert.False(viewModel.Players[SecondPlayerIndex].HasLeft);
    }

    [Fact]
    public void Rejoined_RivalDepartureAlreadyKnown_RecordsItOnce()
    {
        MatchViewModelParts parts = CreateParts(Match.FirstTurnOrder);
        RejoinedMatch rejoinedMatch = CreateRejoinedMatch(parts, EndedMatchReason.Goal);
        parts.MatchPlay.ApplyRejoinedMatch(rejoinedMatch);

        parts.MatchPlay.ApplyRejoinedMatch(rejoinedMatch);

        Assert.Single(parts.Abandonment.Departures);
    }

    [Fact]
    public void Rejoined_AbandonmentClosed_RecordsNoDeparture()
    {
        MatchViewModelParts parts = CreateParts(Match.FirstTurnOrder);
        parts.Abandonment.Dispose();

        parts.MatchPlay.ApplyRejoinedMatch(CreateRejoinedMatch(parts, EndedMatchReason.Goal));

        Assert.Empty(parts.Abandonment.Departures);
    }

    [Fact]
    public void Rejoined_MatchOver_LeavesTheRivalToTheResult()
    {
        MatchViewModelParts parts = CreateParts(Match.FirstTurnOrder);
        MatchEndedEventArgs ending = MatchEndSampleFactory.CreateRivalAbandonment(Match.FirstTurnOrder);
        RejoinedMatch rejoinedMatch = CreateRejoinedMatch(parts, EndedMatchReason.Abandonment) with { Ending = ending };

        parts.MatchPlay.ApplyRejoinedMatch(rejoinedMatch);

        Assert.Empty(parts.Abandonment.Departures);
    }

    private static string DescribeDeparture(EndedMatchReason endReason)
    {
        return endReason == EndedMatchReason.Goal ? Strings.MatchPlayerAtGoal : Strings.MatchPlayerLeft;
    }

    private static (bool HasLeft, string DetailText) SummarizeRival(MatchViewModel viewModel)
    {
        MatchPlayerViewModel rival = viewModel.Players[SecondPlayerIndex];
        return (rival.HasLeft, rival.DetailText);
    }

    private static RejoinedMatch CreateRejoinedMatch(MatchViewModelParts parts, EndedMatchReason rivalEndReason)
    {
        RejoinedMatch rejoinedMatch = RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(parts.JoinedMatch);
        IEnumerable<RejoinedPlayer> players = rejoinedMatch.Players.Select(
            player => player.TurnOrder == Match.SecondTurnOrder
                ? player with { HasEnded = true, EndReason = rivalEndReason }
                : player);
        return rejoinedMatch with { Players = [.. players] };
    }

    [Fact]
    public void ParticipationEnded_RivalDeparture_KeepsOwnPlayInProgress()
    {
        MatchViewModel viewModel = CreateFourPlayerViewModel();

        RaiseFourthPlayerDeparture(EndedMatchReason.Abandonment);

        Assert.True(viewModel.IsOwnPlayInProgress);
    }

    [Fact]
    public async Task OpenExitConfirmation_OwnPlayInProgress_OpensAbandonDialog()
    {
        MatchViewModelParts parts = CreateParts(Match.FirstTurnOrder);
        MatchViewModel viewModel = CreateRegisteredViewModel(parts);

        await viewModel.OpenExitConfirmation();

        Assert.True(parts.Abandonment.IsConfirming);
    }

    [Fact]
    public async Task OpenExitConfirmation_OwnPlayInProgress_ShowsClosingGameNotice()
    {
        MatchViewModelParts parts = CreateParts(Match.FirstTurnOrder);
        MatchViewModel viewModel = CreateRegisteredViewModel(parts);

        await viewModel.OpenExitConfirmation();

        Assert.True(parts.Abandonment.IsClosingGame);
    }

    [Fact]
    public void Constructor_JoinedMatch_KeepsTheMatchId()
    {
        MatchViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);

        Assert.Equal(JoinedMatchSampleFactory.MatchId, viewModel.MatchId);
    }

    [Fact]
    public void Constructor_ClassicFormat_TakesTheBoardSize()
    {
        MatchViewModelParts parts = CreateParts(Match.FirstTurnOrder);

        MatchViewModel viewModel = CreateRegisteredViewModel(parts);

        Assert.Equal(parts.JoinedMatch.GetBoardSize(), viewModel.BoardSize);
    }

    [Fact]
    public void Constructor_PlayerLeftDuringVersus_MarksLeftPlayerRow()
    {
        MatchViewModelParts parts = CreateFourPlayerParts();
        RaiseFourthPlayerDeparture(EndedMatchReason.Abandonment);

        MatchViewModel viewModel = CreateRegisteredViewModel(parts);

        Assert.True(viewModel.Players[FourthPlayerIndex].HasLeft);
    }

    [Fact]
    public void FollowConnection_RivalAlreadyAway_MarksTheRivalAway()
    {
        MatchViewModelParts parts = CreateParts(Match.FirstTurnOrder);
        MatchConnectionViewModel connection = CreateConnection(parts);
        RaiseRivalDisconnection();
        MatchViewModel viewModel = CreateRegisteredViewModel(parts);

        viewModel.FollowConnection(connection);

        Assert.True(viewModel.Players[SecondPlayerIndex].IsAway);
    }

    [Fact]
    public void OpponentDisconnected_ConnectionFollowed_MarksTheRivalAway()
    {
        MatchViewModelParts parts = CreateParts(Match.FirstTurnOrder);
        MatchViewModel viewModel = CreateRegisteredViewModel(parts);
        viewModel.FollowConnection(CreateConnection(parts));

        RaiseRivalDisconnection();

        Assert.True(viewModel.Players[SecondPlayerIndex].IsAway);
    }

    [Fact]
    public void MatchEnded_RivalTakenOutWhileAway_SaysTheRivalLostTheConnection()
    {
        MatchViewModelParts parts = CreateParts(Match.FirstTurnOrder);
        MatchViewModel viewModel = CreateRegisteredViewModel(parts);
        viewModel.FollowConnection(CreateConnection(parts));
        RaiseRivalDisconnection();

        _matchClient.RaiseMatchEnded(MatchEndSampleFactory.CreateRivalAbandonment(Match.FirstTurnOrder));

        string expectedReason = string.Format(
            CultureInfo.CurrentCulture,
            Strings.MatchEndRivalLostConnectionFormat,
            JoinedMatchSampleFactory.RivalNickname);
        Assert.Equal(expectedReason, viewModel.MatchEnd.ReasonText);
    }

    [Fact]
    public async Task FollowDraw_OwnOfferAlreadyPending_ShowsItInTheOwnRow()
    {
        MatchViewModelParts parts = CreateParts(Match.FirstTurnOrder);
        MatchDrawViewModel draw = CreateDraw(parts);
        await draw.OfferDraw();
        MatchViewModel viewModel = CreateRegisteredViewModel(parts);

        viewModel.FollowDraw(draw);

        Assert.True(viewModel.Players[FirstPlayerIndex].HasOfferedDraw);
    }

    [Fact]
    public async Task OfferDraw_DrawFollowed_ShowsItInTheOwnRow()
    {
        MatchViewModelParts parts = CreateParts(Match.FirstTurnOrder);
        MatchDrawViewModel draw = CreateDraw(parts);
        MatchViewModel viewModel = CreateRegisteredViewModel(parts);
        viewModel.FollowDraw(draw);

        await draw.OfferDraw();

        Assert.True(viewModel.Players[FirstPlayerIndex].HasOfferedDraw);
    }

    private MatchConnectionViewModel CreateConnection(MatchViewModelParts parts)
    {
        Func<MatchConnectionViewModel> createConnection = () => new MatchConnectionViewModel(
            parts.JoinedMatch,
            parts.MatchPlay,
            _notificationClient,
            _matchClient,
            _timeProvider);
        MatchConnectionViewModel connection = InlineUiContext.CreateViewModel(createConnection);
        _createdViewModels.Add(connection);
        return connection;
    }

    private MatchDrawViewModel CreateDraw(MatchViewModelParts parts)
    {
        Func<MatchDrawViewModel> createDraw = () => new MatchDrawViewModel(
            parts.JoinedMatch,
            parts.MatchPlay,
            _matchClient,
            _timeProvider);
        MatchDrawViewModel draw = InlineUiContext.CreateViewModel(createDraw);
        _createdViewModels.Add(draw);
        return draw;
    }

    private void RaiseRivalDisconnection()
    {
        var disconnection = new OpponentConnectionEventArgs
        {
            MatchId = JoinedMatchSampleFactory.MatchId,
            TurnOrder = Match.SecondTurnOrder,
        };
        _matchClient.RaiseOpponentDisconnected(disconnection);
    }

    private MatchViewModel CreateViewModel(byte ownTurnOrder)
    {
        MatchViewModelParts parts = CreateParts(ownTurnOrder);
        return CreateRegisteredViewModel(parts);
    }

    [Fact]
    public void ClockTick_ThirtySecondsLeft_MarksTheClockLow()
    {
        MatchViewModelParts parts = CreateParts(Match.FirstTurnOrder);
        using var viewModel = new MatchViewModel(parts.JoinedMatch, parts.Abandonment, parts.MatchPlay, _timeProvider);

        _timeProvider.Advance(_untilThirtySecondsLeft);

        MatchPlayerViewModel turnPlayer = viewModel.Players[FirstPlayerIndex];
        Assert.True(turnPlayer.IsClockLow);
    }

    [Fact]
    public void ClockTick_OneMinuteAfterOpening_ShowsTheClockCountedDown()
    {
        MatchViewModelParts parts = CreateParts(Match.FirstTurnOrder);
        using var viewModel = new MatchViewModel(parts.JoinedMatch, parts.Abandonment, parts.MatchPlay, _timeProvider);

        _timeProvider.Advance(_oneMinuteAfterOpening);

        MatchPlayerViewModel turnPlayer = viewModel.Players[FirstPlayerIndex];
        Assert.Equal(FourMinuteClockText, turnPlayer.ClockText);
    }

    private MatchViewModelParts CreateParts(byte ownTurnOrder)
    {
        JoinedMatch joinedMatch = JoinedMatchSampleFactory.CreateWithOwnTurnOrder(ownTurnOrder);
        return CreateParts(joinedMatch);
    }

    private MatchViewModelParts CreateParts(JoinedMatch joinedMatch)
    {
        MatchPlayViewModel matchPlayViewModel = CreatePlayViewModel(joinedMatch);
        MatchAbandonmentViewModel abandonment = CreateAbandonmentViewModel(joinedMatch, matchPlayViewModel);
        return new MatchViewModelParts(joinedMatch, abandonment, matchPlayViewModel);
    }

    private MatchAbandonmentViewModel CreateAbandonmentViewModel(
        JoinedMatch joinedMatch,
        MatchPlayViewModel matchPlayViewModel)
    {
        Func<MatchAbandonmentViewModel> createViewModel = () => new MatchAbandonmentViewModel(
            joinedMatch,
            matchPlayViewModel,
            _matchClient,
            _timeProvider);
        MatchAbandonmentViewModel viewModel = InlineUiContext.CreateViewModel(createViewModel);
        _createdViewModels.Add(viewModel);
        return viewModel;
    }

    private MatchPlayViewModel CreatePlayViewModel(JoinedMatch joinedMatch)
    {
        Func<MatchPlayViewModel> createViewModel = () => new MatchPlayViewModel(
            joinedMatch,
            _matchClient,
            _timeProvider);
        MatchPlayViewModel viewModel = InlineUiContext.CreateViewModel(createViewModel);
        _createdViewModels.Add(viewModel);
        return viewModel;
    }

    private MatchViewModel CreateRegisteredViewModel(MatchViewModelParts parts)
    {
        var viewModel = new MatchViewModel(parts.JoinedMatch, parts.Abandonment, parts.MatchPlay, _timeProvider);
        _createdViewModels.Add(viewModel);
        return viewModel;
    }

    private static PawnMovedEventArgs CreateRivalFirstMove()
    {
        return PawnMovedSampleFactory.CreateFirstMove(
            JoinedMatchSampleFactory.MatchId,
            JoinedMatchSampleFactory.RivalNickname,
            SecondRowSquare);
    }

    private void RaiseFourthPlayerDeparture(EndedMatchReason endReason)
    {
        ParticipationEndedEventArgs departure = MatchEndSampleFactory.CreateDeparture(
            JoinedMatchSampleFactory.MatchId,
            Match.FourthTurnOrder,
            endReason);
        _matchClient.RaiseParticipationEnded(departure);
    }

    private MatchViewModel CreateFourPlayerViewModel()
    {
        MatchViewModelParts parts = CreateFourPlayerParts();
        return CreateRegisteredViewModel(parts);
    }

    private MatchViewModelParts CreateFourPlayerParts()
    {
        JoinedMatch joinedMatch = JoinedMatchSampleFactory.CreateFourPlayerWithOwnThirdTurn();
        return CreateParts(joinedMatch);
    }

    private sealed record MatchViewModelParts(
        JoinedMatch JoinedMatch,
        MatchAbandonmentViewModel Abandonment,
        MatchPlayViewModel MatchPlay);
}
