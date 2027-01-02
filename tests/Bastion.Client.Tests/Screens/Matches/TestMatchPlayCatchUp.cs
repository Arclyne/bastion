using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Matches;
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

public sealed class TestMatchPlayCatchUp : IDisposable
{
    private const int CenterColumnIndex = 4;
    private const int FirstRowIndex = 0;
    private const int FourthRowIndex = 3;
    private const int LastRowIndex = 8;
    private const string CenterGroove = "e4";
    private const string RivalForwardSquare = "e8";
    private const string OwnForwardSquare = "e2";
    private const string FarSquare = "e6";
    private const short SecondMoveNumber = 2;
    private const short ThirdMoveNumber = 3;
    private const short FourthMoveNumber = 4;
    private const int QuestionsBeforeBelieving = 3;
    private const int AnswersUntilTheServerIsBelieved = QuestionsBeforeBelieving + 1;

    private static readonly BoardCoordinates _ownStart = new(CenterColumnIndex, FirstRowIndex);
    private static readonly BoardCoordinates _forward = new(CenterColumnIndex, FirstRowIndex + 1);
    private static readonly BoardCoordinates _rivalStart = new(CenterColumnIndex, LastRowIndex);
    private static readonly BoardCoordinates _centerGroove = new(CenterColumnIndex, FourthRowIndex);
    private static readonly Wall _centerWall = new(_centerGroove, WallOrientation.Horizontal);
    private static readonly DateTimeOffset _startedAt = new(2026, 11, 15, 18, 0, 0, TimeSpan.Zero);

    private static readonly TimeSpan _moveNotificationWait = TimeSpan.FromSeconds(
        MatchPlayViewModel.MoveNotificationWaitSeconds);

    private readonly FakeMatchClient _matchClient = new();
    private readonly ManualTimeProvider _timeProvider = new(_startedAt);
    private readonly JoinedMatch _joinedMatch = JoinedMatchSampleFactory.CreateWithOwnTurnOrder(Match.FirstTurnOrder);
    private readonly List<MatchPlayViewModel> _viewModels = [];
    private readonly MatchPlayViewModel _matchPlay;
    private int _requestCount;

    public TestMatchPlayCatchUp()
    {
        _matchPlay = Create(_joinedMatch);
    }

    public static TheoryData<Exception> DoubtfulAnswers =>
    [
        new NotYourTurnException(Match.SecondTurnOrder, ThirdMoveNumber, new InvalidOperationException()),
        new IllegalMoveException(),
        new MatchNotJoinedException(),
        new ServerErrorException(),
    ];

    public static TheoryData<Exception> NetworkFailures =>
    [
        new ServerUnreachableException(),
        new ConnectionLostException(),
    ];

    public static TheoryData<Exception> LostAnswers =>
    [
        new ServerUnreachableException(),
        new ConnectionLostException(),
        new ServerErrorException(),
    ];

    public void Dispose()
    {
        _matchPlay.Dispose();
        _viewModels.ForEach(viewModel => viewModel.Dispose());
    }

    [Theory]
    [MemberData(nameof(DoubtfulAnswers))]
    public async Task SelectSquare_DoubtfulAnswer_AsksForTheState(Exception failure)
    {
        _matchClient.MoveFailure = failure;

        await MoveForward();

        Assert.Equal(1, _requestCount);
    }

    [Theory]
    [MemberData(nameof(NetworkFailures))]
    public async Task SelectSquare_NetworkFailure_LeavesTheStateToTheReconnection(Exception failure)
    {
        _matchClient.MoveFailure = failure;

        await MoveForward();

        Assert.Equal(0, _requestCount);
    }

    [Theory]
    [MemberData(nameof(LostAnswers))]
    public async Task SelectSquare_AnswerLostAfterTheMove_ShowsNoNotice(Exception failure)
    {
        PawnMovedEventArgs ownMove = CreateOwnMove(SecondMoveNumber);
        _matchClient.MoveStarted = () => _matchClient.RaisePawnMoved(ownMove);
        _matchClient.MoveFailure = failure;

        await MoveForward();

        Assert.False(_matchPlay.HasNotice);
    }

    [Fact]
    public async Task PlaceWall_Rejected_AsksForTheState()
    {
        _matchClient.WallFailure = new IllegalWallException(
            WallPlacementRejection.GrooveTaken,
            blockedTurnOrder: null,
            new InvalidOperationException());

        await _matchPlay.PlaceWall(_centerWall);

        Assert.Equal(1, _requestCount);
    }

    [Fact]
    public async Task SelectSquare_OwnMoveNeverCameBack_DoubtsTheConnection()
    {
        bool isConnectionDoubted = false;
        _matchPlay.ConnectionDoubted += (_, _) => isConnectionDoubted = true;
        await MoveForward();

        _timeProvider.Advance(_moveNotificationWait);

        Assert.True(isConnectionDoubted);
    }

    [Fact]
    public async Task SelectSquare_StateOnItsWay_ListsNoSquares()
    {
        await SendDoubtfulMove();

        await _matchPlay.SelectSquare(_ownStart);

        Assert.Empty(_matchPlay.ReachableSquares);
    }

    [Fact]
    public async Task CanPlaceWall_StateOnItsWay_ReturnsFalse()
    {
        await SendDoubtfulMove();

        Assert.False(_matchPlay.CanPlaceWall());
    }

    [Fact]
    public async Task ApplyRejoinedMatch_StateOnItsWay_LetsThePlayerPlay()
    {
        await SendDoubtfulMove();

        _matchPlay.ApplyRejoinedMatch(CreateState());

        Assert.False(_matchPlay.IsBusy);
    }

    [Fact]
    public async Task ApplyRejoinedMatch_TheMoveHadArrived_RemovesTheNotice()
    {
        _matchClient.MoveFailure = new ServerErrorException();
        await MoveForward();

        _matchPlay.ApplyRejoinedMatch(CreateState());

        Assert.False(_matchPlay.HasNotice);
    }

    [Fact]
    public async Task ApplyRejoinedMatch_TheMoveNeverArrived_KeepsTheNotice()
    {
        _matchClient.MoveFailure = new ServerErrorException();
        await MoveForward();
        RejoinedMatch unchangedMatch = CreateState() with { NextMoveNumber = Match.FirstMoveNumber };

        _matchPlay.ApplyRejoinedMatch(unchangedMatch);

        Assert.Equal(Strings.MatchMoveFailed, _matchPlay.NoticeText);
    }

    [Fact]
    public void WallPlaced_AlreadyInTheState_KeepsOneWall()
    {
        _matchPlay.ApplyRejoinedMatch(CreateState());
        WallPlacedEventArgs repeatedWall = WallPlacedSampleFactory.CreateFirstWall(
            JoinedMatchSampleFactory.RivalNickname,
            CenterGroove);

        _matchClient.RaiseWallPlaced(repeatedWall);

        Assert.Single(_matchPlay.Walls);
    }

    [Fact]
    public void ApplyRejoinedMatch_WallAlreadyOnTheBoard_KeepsOneWall()
    {
        WallPlacedEventArgs rivalWall = WallPlacedSampleFactory.CreateFirstWall(
            JoinedMatchSampleFactory.RivalNickname,
            CenterGroove);
        _matchClient.RaiseWallPlaced(rivalWall);

        _matchPlay.ApplyRejoinedMatch(CreateState());

        Assert.Single(_matchPlay.Walls);
    }

    [Fact]
    public async Task ApplyRejoinedMatch_PawnSelected_ClearsTheSelection()
    {
        await _matchPlay.SelectSquare(_ownStart);

        _matchPlay.ApplyRejoinedMatch(CreateState());

        Assert.Null(_matchPlay.SelectedPawn);
    }

    [Fact]
    public async Task SelectSquare_MoveSent_ClearsTheSelection()
    {
        await MoveForward();

        Assert.Null(_matchPlay.SelectedPawn);
    }

    [Fact]
    public void PawnMoved_AlreadyInTheState_KeepsThePawn()
    {
        _matchPlay.ApplyRejoinedMatch(CreateState());
        PawnMovedEventArgs oldMove = CreateRivalMove(FarSquare, ThirdMoveNumber);

        _matchClient.RaisePawnMoved(oldMove);

        Assert.Equal(RivalForwardSquare, BoardLayout.ToSquare(_matchPlay.Pawns[Match.SecondTurnOrder]));
    }

    [Fact]
    public void PawnMoved_AlreadyInTheState_AsksForNothing()
    {
        _matchPlay.ApplyRejoinedMatch(CreateState());
        PawnMovedEventArgs oldMove = CreateRivalMove(FarSquare, ThirdMoveNumber);

        _matchClient.RaisePawnMoved(oldMove);

        Assert.Equal(0, _requestCount);
    }

    [Fact]
    public void PawnMoved_EarlierMoveMissing_AsksForTheState()
    {
        PawnMovedEventArgs laterMove = CreateRivalMove(RivalForwardSquare, ThirdMoveNumber);

        _matchClient.RaisePawnMoved(laterMove);

        Assert.Equal(1, _requestCount);
    }

    [Fact]
    public void PawnMoved_EarlierMoveMissing_KeepsTheBoard()
    {
        PawnMovedEventArgs laterMove = CreateRivalMove(RivalForwardSquare, ThirdMoveNumber);

        _matchClient.RaisePawnMoved(laterMove);

        Assert.Equal(_rivalStart, _matchPlay.Pawns[Match.SecondTurnOrder]);
    }

    [Fact]
    public void WallPlaced_EarlierMoveMissing_AsksForTheState()
    {
        WallPlacedEventArgs laterWall = CreateRivalWall(ThirdMoveNumber);

        _matchClient.RaiseWallPlaced(laterWall);

        Assert.Equal(1, _requestCount);
    }

    [Fact]
    public void ApplyRejoinedMatch_OlderThanTheBoard_KeepsTheNewerMove()
    {
        _matchPlay.ApplyRejoinedMatch(CreateState());
        _matchClient.RaisePawnMoved(CreateOwnMove(FourthMoveNumber));

        _matchPlay.ApplyRejoinedMatch(CreateState());

        Assert.Equal(_forward, _matchPlay.Pawns[Match.FirstTurnOrder]);
    }

    [Fact]
    public void ApplyRejoinedMatch_OlderThanTheBoard_AsksAgain()
    {
        _matchPlay.ApplyRejoinedMatch(CreateState());
        _matchClient.RaisePawnMoved(CreateOwnMove(FourthMoveNumber));

        _matchPlay.ApplyRejoinedMatch(CreateState());

        Assert.Equal(1, _requestCount);
    }

    [Fact]
    public void ApplyRejoinedMatch_ServerInsistsOnAnOlderState_TakesItsWord()
    {
        _matchPlay.ApplyRejoinedMatch(CreateState());
        _matchClient.RaisePawnMoved(CreateOwnMove(FourthMoveNumber));

        AnswerWithAnOlderState(AnswersUntilTheServerIsBelieved);

        Assert.Equal(_ownStart, _matchPlay.Pawns[Match.FirstTurnOrder]);
    }

    [Fact]
    public void ApplyRejoinedMatch_OlderStateAlreadyBelieved_AsksNoMore()
    {
        _matchPlay.ApplyRejoinedMatch(CreateState());
        _matchClient.RaisePawnMoved(CreateOwnMove(FourthMoveNumber));

        AnswerWithAnOlderState(AnswersUntilTheServerIsBelieved + 1);

        Assert.Equal(QuestionsBeforeBelieving, _requestCount);
    }

    [Fact]
    public void ApplyRejoinedMatch_DepartureAlreadyDenied_AsksNoMore()
    {
        _matchClient.RaiseParticipationEnded(MatchEndSampleFactory.CreateSecondTurnDeparture(Match.FirstMoveNumber));

        AnswerWithAnOlderState(AnswersUntilTheServerIsBelieved + 1);

        Assert.Equal(QuestionsBeforeBelieving, _requestCount);
    }

    [Fact]
    public void ApplyRejoinedMatch_NewDoubtAfterBelieving_AsksAgain()
    {
        _matchPlay.ApplyRejoinedMatch(CreateState());
        _matchClient.RaisePawnMoved(CreateOwnMove(FourthMoveNumber));
        AnswerWithAnOlderState(AnswersUntilTheServerIsBelieved);
        _matchClient.RaisePawnMoved(CreateOwnMove(FourthMoveNumber));

        AnswerWithAnOlderState(answerCount: 1);

        Assert.Equal(QuestionsBeforeBelieving + 1, _requestCount);
    }

    [Fact]
    public void ApplyRejoinedMatch_MoveAnnouncedWhileOffline_AsksAgain()
    {
        _matchPlay.GoOffline();
        _matchClient.RaisePawnMoved(CreateOwnMove(FourthMoveNumber));

        _matchPlay.ApplyRejoinedMatch(CreateState());

        Assert.Equal(1, _requestCount);
    }

    [Fact]
    public void PawnMoved_EarlierMoveMissingWhileOffline_LeavesTheStateToTheReconnection()
    {
        _matchPlay.GoOffline();

        _matchClient.RaisePawnMoved(CreateOwnMove(FourthMoveNumber));

        Assert.Equal(0, _requestCount);
    }

    [Fact]
    public void ApplyRejoinedMatch_OlderButEnded_EndsTheMatch()
    {
        _matchPlay.ApplyRejoinedMatch(CreateState());
        _matchClient.RaisePawnMoved(CreateOwnMove(FourthMoveNumber));
        RejoinedMatch endedMatch = RejoinedMatchSampleFactory.CreateEndedByRivalClaim(_joinedMatch);

        _matchPlay.ApplyRejoinedMatch(endedMatch);

        Assert.True(_matchPlay.IsMatchOver);
    }

    [Fact]
    public void ApplyRejoinedMatch_SameMoveAsTheBoard_AsksForNothing()
    {
        _matchPlay.ApplyRejoinedMatch(CreateState());

        _matchPlay.ApplyRejoinedMatch(CreateState());

        Assert.Equal(0, _requestCount);
    }

    [Fact]
    public void ApplyRejoinedMatch_PlayerHadEnded_HidesTheirPawn()
    {
        _matchPlay.ApplyRejoinedMatch(CreateStateWithRivalGone());

        Assert.False(_matchPlay.Pawns.ContainsKey(Match.SecondTurnOrder));
    }

    [Fact]
    public void ApplyRejoinedMatch_EndedPlayerComesBack_AsksAgain()
    {
        _matchPlay.ApplyRejoinedMatch(CreateStateWithRivalGone());

        _matchPlay.ApplyRejoinedMatch(CreateState());

        Assert.Equal(1, _requestCount);
    }

    [Fact]
    public async Task PawnMoved_EarlierMoveMissing_ClearsTheSelection()
    {
        await _matchPlay.SelectSquare(_ownStart);

        _matchClient.RaisePawnMoved(CreateRivalMove(RivalForwardSquare, FourthMoveNumber));

        Assert.Null(_matchPlay.SelectedPawn);
    }

    [Fact]
    public void PawnMoved_EarlierMoveMissing_TellsTheBoardItHasToWait()
    {
        bool wasBusyWhenTold = false;
        _matchPlay.StateChanged += (_, _) => wasBusyWhenTold = _matchPlay.IsBusy;

        _matchClient.RaisePawnMoved(CreateRivalMove(RivalForwardSquare, FourthMoveNumber));

        Assert.True(wasBusyWhenTold);
    }

    [Fact]
    public void ApplyRejoinedMatch_RivalHadLeft_AsksAgain()
    {
        MatchPlayViewModel fourPlayerPlay = CreateFourPlayer();
        _matchClient.RaiseParticipationEnded(MatchEndSampleFactory.CreateFirstTurnDeparture(Match.FirstMoveNumber));

        fourPlayerPlay.ApplyRejoinedMatch(CreateState());

        Assert.Equal(1, _requestCount);
    }

    [Fact]
    public void ParticipationEnded_EarlierMoveMissing_AsksForTheState()
    {
        CreateFourPlayer();

        _matchClient.RaiseParticipationEnded(MatchEndSampleFactory.CreateFirstTurnDeparture(ThirdMoveNumber));

        Assert.Equal(1, _requestCount);
    }

    [Fact]
    public void ParticipationEnded_EarlierMoveMissing_KeepsTheMoveNumber()
    {
        MatchPlayViewModel fourPlayerPlay = CreateFourPlayer();

        _matchClient.RaiseParticipationEnded(MatchEndSampleFactory.CreateFirstTurnDeparture(ThirdMoveNumber));

        Assert.Equal(Match.FirstMoveNumber, fourPlayerPlay.NextMoveNumber);
    }

    [Fact]
    public void ParticipationEnded_Repeated_KeepsTheTurn()
    {
        MatchPlayViewModel fourPlayerPlay = CreateFourPlayer();
        ParticipationEndedEventArgs departure = MatchEndSampleFactory.CreateFirstTurnDeparture(Match.FirstMoveNumber);
        ParticipationEndedEventArgs laterDeparture = MatchEndSampleFactory.CreateSecondTurnDeparture(
            Match.FirstMoveNumber);
        _matchClient.RaiseParticipationEnded(departure);
        _matchClient.RaiseParticipationEnded(laterDeparture);

        _matchClient.RaiseParticipationEnded(departure);

        Assert.Equal(Match.ThirdTurnOrder, fourPlayerPlay.CurrentTurnOrder);
    }

    private static RejoinedPlayer MarkRivalAsGone(RejoinedPlayer player)
    {
        return player with { HasEnded = player.TurnOrder == Match.SecondTurnOrder };
    }

    private static PawnMovedEventArgs CreateRivalMove(string toSquare, short nextMoveNumber)
    {
        return CreateMove(JoinedMatchSampleFactory.RivalNickname, toSquare, nextMoveNumber);
    }

    private static PawnMovedEventArgs CreateOwnMove(short nextMoveNumber)
    {
        return CreateMove(JoinedMatchSampleFactory.OwnNickname, OwnForwardSquare, nextMoveNumber);
    }

    private static PawnMovedEventArgs CreateMove(string moverNickname, string toSquare, short nextMoveNumber)
    {
        return new PawnMovedEventArgs
        {
            MatchId = JoinedMatchSampleFactory.MatchId,
            MoverNickname = moverNickname,
            ToSquare = toSquare,
            NextTurnOrder = Match.FirstTurnOrder,
            NextMoveNumber = nextMoveNumber,
            RemainingClockMilliseconds = null,
        };
    }

    private static WallPlacedEventArgs CreateRivalWall(short nextMoveNumber)
    {
        return new WallPlacedEventArgs
        {
            MatchId = JoinedMatchSampleFactory.MatchId,
            PlacerNickname = JoinedMatchSampleFactory.RivalNickname,
            Groove = CenterGroove,
            Orientation = PlacedWallOrientation.Horizontal,
            RemainingWalls = WallPlacedSampleFactory.WallsLeftAfterFirstWall,
            NextTurnOrder = Match.FirstTurnOrder,
            NextMoveNumber = nextMoveNumber,
            RemainingClockMilliseconds = null,
        };
    }

    private RejoinedMatch CreateState()
    {
        return RejoinedMatchSampleFactory.CreateAfterRivalWallAndMove(_joinedMatch);
    }

    private RejoinedMatch CreateStateWithRivalGone()
    {
        RejoinedMatch state = CreateState();
        RejoinedPlayer[] players = [.. state.Players.Select(MarkRivalAsGone)];
        return state with { Players = players };
    }

    private async Task MoveForward()
    {
        await _matchPlay.SelectSquare(_ownStart);
        await _matchPlay.SelectSquare(_forward);
    }

    private async Task SendDoubtfulMove()
    {
        _matchClient.MoveFailure = new ServerErrorException();
        await MoveForward();
    }

    private void AnswerWithAnOlderState(int answerCount)
    {
        for (int answerNumber = 1; answerNumber <= answerCount; answerNumber++)
        {
            _matchPlay.ApplyRejoinedMatch(CreateState());
        }
    }

    private MatchPlayViewModel CreateFourPlayer()
    {
        _matchPlay.Dispose();
        JoinedMatch fourPlayerMatch = JoinedMatchSampleFactory.CreateFourPlayerWithOwnThirdTurn();
        return Create(fourPlayerMatch);
    }

    private MatchPlayViewModel Create(JoinedMatch joinedMatch)
    {
        Func<MatchPlayViewModel> createViewModel = () => new MatchPlayViewModel(
            joinedMatch,
            _matchClient,
            _timeProvider);
        MatchPlayViewModel viewModel = InlineUiContext.CreateViewModel(createViewModel);
        viewModel.StateRequested += HandleStateRequested;
        _viewModels.Add(viewModel);
        return viewModel;
    }

    private void HandleStateRequested(object? sender, EventArgs e)
    {
        _requestCount++;
    }
}
