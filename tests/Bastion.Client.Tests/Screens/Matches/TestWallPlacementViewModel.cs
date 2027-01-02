using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Matches.Moves;
using Bastion.Client.Networking.Notifications.Matches;
using Bastion.Client.Screens.Matches;
using Bastion.Client.Screens.Matches.Walls;
using Bastion.Client.Tests.Fakes;
using Bastion.Domain.Matches;
using Bastion.Domain.Matches.Boards;
using Bastion.Domain.Matches.Walls;
using Xunit;

namespace Bastion.Client.Tests.Screens.Matches;

public sealed class TestWallPlacementViewModel : IDisposable
{
    private const int CenterColumnIndex = 4;
    private const int FourthRowIndex = 3;
    private const int LastColumnIndex = 8;
    private const int FirstRowIndex = 0;
    private const string CenterGroove = "e4";
    private const int SingleWall = 1;

    private static readonly BoardCoordinates _centerGroove = new(CenterColumnIndex, FourthRowIndex);
    private static readonly BoardCoordinates _lastColumnGroove = new(LastColumnIndex, FirstRowIndex);
    private static readonly BoardCoordinates _otherGroove = new(FirstRowIndex, FourthRowIndex);
    private static readonly BoardCoordinates _ownStart = new(CenterColumnIndex, FirstRowIndex);
    private static readonly BoardCoordinates _squareAhead = new(CenterColumnIndex, FirstRowIndex + 1);
    private static readonly TimeSpan _moveNotificationWait =
        TimeSpan.FromSeconds(MatchPlayViewModel.MoveNotificationWaitSeconds);

    private static readonly Wall _centerHorizontalWall = new(_centerGroove, WallOrientation.Horizontal);
    private static readonly Wall _centerVerticalWall = new(_centerGroove, WallOrientation.Vertical);
    private static readonly DateTimeOffset _startedAt = new(2026, 11, 15, 18, 0, 0, TimeSpan.Zero);

    private readonly FakeMatchClient _matchClient = new();
    private readonly ManualTimeProvider _timeProvider = new(_startedAt);
    private readonly List<IDisposable> _viewModels = [];

    public void Dispose()
    {
        _viewModels.ForEach(DisposeViewModel);
    }

    [Fact]
    public void Start_OwnTurn_Activates()
    {
        WallPlacementViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);

        viewModel.Start();

        Assert.True(viewModel.IsActive);
    }

    [Fact]
    public void Start_RivalTurn_StaysIdle()
    {
        WallPlacementViewModel viewModel = CreateViewModel(Match.SecondTurnOrder);

        viewModel.Start();

        Assert.False(viewModel.IsActive);
    }

    [Fact]
    public void Start_OwnTurn_AsksForAGroove()
    {
        WallPlacementViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);

        viewModel.Start();

        Assert.Equal(Strings.MatchWallChooseHint, viewModel.HintText);
    }

    [Fact]
    public async Task Start_PawnSelected_ClearsTheSelection()
    {
        MatchPlayViewModel matchPlayViewModel = CreateMatchPlay(Match.FirstTurnOrder);
        WallPlacementViewModel viewModel = Follow(matchPlayViewModel);
        await matchPlayViewModel.SelectSquare(_ownStart);

        viewModel.Start();

        Assert.Null(matchPlayViewModel.SelectedPawn);
    }

    [Fact]
    public void CanStart_OwnTurn_ReturnsTrue()
    {
        WallPlacementViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);

        Assert.True(viewModel.CanStart);
    }

    [Fact]
    public void HasHint_NotPlacingAWall_ReturnsFalse()
    {
        WallPlacementViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);

        Assert.False(viewModel.HasHint);
    }

    [Fact]
    public void HoverGroove_FreeGroove_ShowsTheWall()
    {
        WallPlacementViewModel viewModel = CreateActiveViewModel();

        viewModel.HoverGroove(_centerGroove);

        Assert.Equal(_centerHorizontalWall, viewModel.HoveredWall);
    }

    [Fact]
    public void HoverGroove_AnotherGroove_MovesTheWall()
    {
        WallPlacementViewModel viewModel = CreateActiveViewModel();
        viewModel.HoverGroove(_otherGroove);

        viewModel.HoverGroove(_centerGroove);

        Assert.Equal(_centerHorizontalWall, viewModel.HoveredWall);
    }

    [Fact]
    public void HoverGroove_NotPlacingAWall_ShowsNothing()
    {
        WallPlacementViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);

        viewModel.HoverGroove(_centerGroove);

        Assert.Null(viewModel.HoveredWall);
    }

    [Fact]
    public void HoverGroove_WallAlreadyChosen_ShowsNothing()
    {
        WallPlacementViewModel viewModel = CreateViewModelWithChosenGroove();

        viewModel.HoverGroove(_otherGroove);

        Assert.Null(viewModel.HoveredWall);
    }

    [Fact]
    public void Rotate_WallUnderTheCursor_TurnsIt()
    {
        WallPlacementViewModel viewModel = CreateActiveViewModel();
        viewModel.HoverGroove(_centerGroove);

        viewModel.Rotate();

        Assert.Equal(_centerVerticalWall, viewModel.HoveredWall);
    }

    [Fact]
    public void ChooseGroove_FreeGroove_AsksToConfirm()
    {
        WallPlacementViewModel viewModel = CreateViewModelWithChosenGroove();

        Assert.Equal(Strings.MatchWallPendingHint, viewModel.HintText);
    }

    [Fact]
    public void ChooseGroove_NoRoomAfterAFreeOne_RemovesThePendingWall()
    {
        WallPlacementViewModel viewModel = CreateViewModelWithChosenGroove();

        viewModel.ChooseGroove(_lastColumnGroove);

        Assert.Null(viewModel.PendingWall);
    }

    [Fact]
    public void Dispose_TurnPassesLater_StopsFollowingTheBoard()
    {
        WallPlacementViewModel viewModel = CreateActiveViewModel();
        WallPlacedEventArgs ownWall = WallPlacedSampleFactory.CreateFirstWall(
            JoinedMatchSampleFactory.OwnNickname,
            CenterGroove);
        viewModel.Dispose();

        _matchClient.RaiseWallPlaced(ownWall);

        Assert.True(viewModel.IsActive);
    }

    [Fact]
    public void HoverGroove_FreeGroove_MarksWallValid()
    {
        WallPlacementViewModel viewModel = CreateActiveViewModel();

        viewModel.HoverGroove(_centerGroove);

        Assert.True(viewModel.IsHoveredWallValid);
    }

    [Fact]
    public void HoverGroove_GrooveOnLastColumn_ShowsOutOfBoard()
    {
        WallPlacementViewModel viewModel = CreateActiveViewModel();

        viewModel.HoverGroove(_lastColumnGroove);

        Assert.Equal(Strings.MatchWallOutOfBoard, viewModel.HintText);
    }

    [Fact]
    public void ChooseGroove_FreeGroove_KeepsPendingWall()
    {
        WallPlacementViewModel viewModel = CreateActiveViewModel();

        viewModel.ChooseGroove(_centerGroove);

        Assert.Equal(_centerHorizontalWall, viewModel.PendingWall);
    }

    [Fact]
    public void ChooseGroove_GrooveTaken_ShowsGrooveTaken()
    {
        WallPlacementViewModel viewModel = CreateViewModel(Match.SecondTurnOrder);
        WallPlacedEventArgs rivalWall = WallPlacedSampleFactory.CreateFirstWall(
            JoinedMatchSampleFactory.RivalNickname,
            CenterGroove);
        _matchClient.RaiseWallPlaced(rivalWall);
        viewModel.Start();

        viewModel.ChooseGroove(_centerGroove);

        Assert.Equal(Strings.MatchWallGrooveTaken, viewModel.HintText);
    }

    [Fact]
    public void Rotate_PendingWall_TurnsPendingWallVertical()
    {
        WallPlacementViewModel viewModel = CreateViewModelWithChosenGroove();

        viewModel.Rotate();

        Assert.Equal(_centerVerticalWall, viewModel.PendingWall);
    }

    [Fact]
    public async Task Confirm_PendingWall_SendsPendingWall()
    {
        WallPlacementViewModel viewModel = CreateViewModelWithChosenGroove();

        await viewModel.Confirm();

        Assert.Equal(CenterGroove, _matchClient.LastWall?.Groove);
    }

    [Fact]
    public async Task Confirm_AcceptedBeforeWallPlaced_KeepsPendingWall()
    {
        WallPlacementViewModel viewModel = CreateViewModelWithChosenGroove();

        await viewModel.Confirm();

        Assert.Equal(_centerHorizontalWall, viewModel.PendingWall);
    }

    [Fact]
    public async Task Confirm_TwiceBeforeWallPlaced_SendsOneWall()
    {
        WallPlacementViewModel viewModel = CreateViewModelWithChosenGroove();
        await viewModel.Confirm();

        await viewModel.Confirm();

        Assert.Equal(SingleWall, _matchClient.PlacedWallCount);
    }

    [Fact]
    public async Task Confirm_Rejected_StaysInWallMode()
    {
        WallPlacementViewModel viewModel = CreateViewModelWithChosenGroove();
        var cause = new InvalidOperationException();
        var grooveTaken = new IllegalWallException(WallPlacementRejection.GrooveTaken, blockedTurnOrder: null, cause);
        _matchClient.WallFailure = grooveTaken;

        await viewModel.Confirm();

        Assert.True(viewModel.IsActive);
    }

    [Fact]
    public async Task Confirm_Rejected_AsksForAnotherGroove()
    {
        WallPlacementViewModel viewModel = CreateViewModelWithChosenGroove();
        _matchClient.WallFailure = new ServerErrorException();

        await viewModel.Confirm();

        Assert.Equal(Strings.MatchWallChooseHint, viewModel.HintText);
    }

    [Fact]
    public async Task Start_MoveTurnedDownBefore_RemovesTheOldNotice()
    {
        MatchPlayViewModel matchPlayViewModel = CreateMatchPlay(Match.FirstTurnOrder);
        WallPlacementViewModel viewModel = Follow(matchPlayViewModel);
        await matchPlayViewModel.SelectSquare(_ownStart);
        await matchPlayViewModel.SelectSquare(_centerGroove);

        viewModel.Start();

        Assert.False(matchPlayViewModel.HasNotice);
    }

    [Fact]
    public async Task Rotate_WallAlreadySent_KeepsThePendingWall()
    {
        WallPlacementViewModel viewModel = CreateViewModelWithChosenGroove();
        await viewModel.Confirm();

        viewModel.Rotate();

        Assert.Equal(_centerHorizontalWall, viewModel.PendingWall);
    }

    [Fact]
    public async Task ChooseGroove_WallAlreadySent_KeepsThePendingWall()
    {
        WallPlacementViewModel viewModel = CreateViewModelWithChosenGroove();
        await viewModel.Confirm();

        viewModel.ChooseGroove(_otherGroove);

        Assert.Equal(_centerHorizontalWall, viewModel.PendingWall);
    }

    [Fact]
    public async Task Cancel_WallAlreadySent_StaysInWallMode()
    {
        WallPlacementViewModel viewModel = CreateViewModelWithChosenGroove();
        await viewModel.Confirm();

        viewModel.Cancel();

        Assert.True(viewModel.IsActive);
    }

    [Fact]
    public async Task CanConfirm_WallAlreadySent_ReturnsFalse()
    {
        WallPlacementViewModel viewModel = CreateViewModelWithChosenGroove();

        await viewModel.Confirm();

        Assert.False(viewModel.CanConfirm);
    }

    [Fact]
    public void CanConfirm_PendingWall_ReturnsTrue()
    {
        WallPlacementViewModel viewModel = CreateViewModelWithChosenGroove();

        Assert.True(viewModel.CanConfirm);
    }

    [Fact]
    public void CanConfirm_NoPendingWall_ReturnsFalse()
    {
        WallPlacementViewModel viewModel = CreateActiveViewModel();

        Assert.False(viewModel.CanConfirm);
    }

    [Fact]
    public async Task CanAdjust_WallNeverCameBack_AllowsChangingItAgain()
    {
        MatchPlayViewModel matchPlayViewModel = CreateMatchPlay(Match.FirstTurnOrder);
        WallPlacementViewModel viewModel = Follow(matchPlayViewModel);
        viewModel.Start();
        viewModel.ChooseGroove(_centerGroove);
        await viewModel.Confirm();

        _timeProvider.Advance(_moveNotificationWait);

        Assert.True(viewModel.CanAdjust);
    }

    [Fact]
    public async Task CanStart_PawnMoveOnItsWay_ReturnsFalse()
    {
        MatchPlayViewModel matchPlayViewModel = CreateMatchPlay(Match.FirstTurnOrder);
        WallPlacementViewModel viewModel = Follow(matchPlayViewModel);
        await matchPlayViewModel.SelectSquare(_ownStart);

        await matchPlayViewModel.SelectSquare(_squareAhead);

        Assert.False(viewModel.CanStart);
    }

    [Fact]
    public void Rotate_NotPlacingAWall_KeepsTheOrientation()
    {
        WallPlacementViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);
        viewModel.Rotate();
        viewModel.Start();

        viewModel.ChooseGroove(_centerGroove);

        Assert.Equal(_centerHorizontalWall, viewModel.PendingWall);
    }

    [Fact]
    public async Task Confirm_NoPendingWall_SendsNothing()
    {
        WallPlacementViewModel viewModel = CreateActiveViewModel();

        await viewModel.Confirm();

        Assert.Equal(0, _matchClient.PlacedWallCount);
    }

    [Fact]
    public void WallPlaced_TurnPassed_RemovesTheGhostWall()
    {
        WallPlacementViewModel viewModel = CreateActiveViewModel();
        viewModel.HoverGroove(_otherGroove);
        WallPlacedEventArgs ownWall = WallPlacedSampleFactory.CreateFirstWall(
            JoinedMatchSampleFactory.OwnNickname,
            CenterGroove);

        _matchClient.RaiseWallPlaced(ownWall);

        Assert.Null(viewModel.HoveredWall);
    }

    [Fact]
    public void Cancel_PendingWall_ClearsPendingWall()
    {
        WallPlacementViewModel viewModel = CreateViewModelWithChosenGroove();

        viewModel.Cancel();

        Assert.Null(viewModel.PendingWall);
    }

    [Fact]
    public void Cancel_PendingWall_RemovesTheHint()
    {
        WallPlacementViewModel viewModel = CreateViewModelWithChosenGroove();

        viewModel.Cancel();

        Assert.Empty(viewModel.HintText);
    }

    [Fact]
    public void WallPlaced_TurnPassed_LeavesWallMode()
    {
        WallPlacementViewModel viewModel = CreateActiveViewModel();
        WallPlacedEventArgs ownWall = WallPlacedSampleFactory.CreateFirstWall(
            JoinedMatchSampleFactory.OwnNickname,
            CenterGroove);

        _matchClient.RaiseWallPlaced(ownWall);

        Assert.False(viewModel.IsActive);
    }

    private static void DisposeViewModel(IDisposable viewModel)
    {
        viewModel.Dispose();
    }

    private WallPlacementViewModel CreateViewModelWithChosenGroove()
    {
        WallPlacementViewModel viewModel = CreateActiveViewModel();
        viewModel.ChooseGroove(_centerGroove);
        return viewModel;
    }

    private WallPlacementViewModel CreateActiveViewModel()
    {
        WallPlacementViewModel viewModel = CreateViewModel(Match.FirstTurnOrder);
        viewModel.Start();
        return viewModel;
    }

    private WallPlacementViewModel CreateViewModel(byte ownTurnOrder)
    {
        MatchPlayViewModel matchPlayViewModel = CreateMatchPlay(ownTurnOrder);
        return Follow(matchPlayViewModel);
    }

    private WallPlacementViewModel Follow(MatchPlayViewModel matchPlayViewModel)
    {
        var viewModel = new WallPlacementViewModel(matchPlayViewModel);
        _viewModels.Add(viewModel);
        return viewModel;
    }

    private MatchPlayViewModel CreateMatchPlay(byte ownTurnOrder)
    {
        JoinedMatch joinedMatch = JoinedMatchSampleFactory.CreateWithOwnTurnOrder(ownTurnOrder);
        Func<MatchPlayViewModel> createViewModel = () => new MatchPlayViewModel(
            joinedMatch,
            _matchClient,
            _timeProvider);
        MatchPlayViewModel matchPlayViewModel = InlineUiContext.CreateViewModel(createViewModel);
        _viewModels.Add(matchPlayViewModel);
        return matchPlayViewModel;
    }
}
