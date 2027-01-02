using System;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Domain.Common;
using Bastion.Domain.Matches.Boards;
using Bastion.Domain.Matches.Walls;
using Gum.Mvvm;

namespace Bastion.Client.Screens.Matches.Walls;

public sealed class WallPlacementViewModel : ViewModel, IDisposable
{
    private readonly MatchPlayViewModel _matchPlayViewModel;
    private WallOrientation _orientation = WallOrientation.Horizontal;

    public WallPlacementViewModel(MatchPlayViewModel matchPlayViewModel)
    {
        ArgumentNullException.ThrowIfNull(matchPlayViewModel);

        _matchPlayViewModel = matchPlayViewModel;
        HintText = string.Empty;
        CanStart = matchPlayViewModel.CanPlaceWall();
        CanAdjust = true;
        _matchPlayViewModel.StateChanged += HandleMatchPlayStateChanged;
    }

    public bool IsActive
    {
        get => Get<bool>();
        private set => Set(value);
    }

    [DependsOn(nameof(IsActive))]
    public bool IsIdle => !IsActive;

    public bool CanStart
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool CanAdjust
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public Wall? PendingWall
    {
        get => Get<Wall?>();
        private set => Set(value);
    }

    [DependsOn(nameof(PendingWall))]
    [DependsOn(nameof(CanAdjust))]
    public bool CanConfirm => PendingWall is not null && CanAdjust;

    public string HintText
    {
        get => Get<string>();
        private set => Set(value);
    }

    [DependsOn(nameof(HintText))]
    public bool HasHint => HintText.Length > 0;

    public Wall? HoveredWall { get; private set; }

    public bool IsHoveredWallValid { get; private set; }

    public void Start()
    {
        if (!_matchPlayViewModel.CanPlaceWall())
        {
            return;
        }

        _matchPlayViewModel.ClearSelection();
        _matchPlayViewModel.ClearNotice();
        PendingWall = null;
        HoveredWall = null;
        HintText = Strings.MatchWallChooseHint;
        IsActive = true;
    }

    public void Cancel()
    {
        if (!CanAdjust)
        {
            return;
        }

        Leave();
    }

    public void Rotate()
    {
        if (!IsActive || !CanAdjust)
        {
            return;
        }

        _orientation = _orientation == WallOrientation.Horizontal
            ? WallOrientation.Vertical
            : WallOrientation.Horizontal;
        if (PendingWall is not null)
        {
            ChooseGroove(PendingWall.Groove);
            return;
        }

        if (HoveredWall is not null)
        {
            ShowHoveredWall(HoveredWall.Groove);
        }
    }

    public void HoverGroove(BoardCoordinates groove)
    {
        ArgumentNullException.ThrowIfNull(groove);

        bool isSameGroove = HoveredWall is not null && HoveredWall.Groove == groove;
        if (!IsActive || PendingWall is not null || isSameGroove)
        {
            return;
        }

        ShowHoveredWall(groove);
    }

    public void ClearHover()
    {
        HoveredWall = null;
    }

    public void ChooseGroove(BoardCoordinates groove)
    {
        ArgumentNullException.ThrowIfNull(groove);

        if (!IsActive || !CanAdjust)
        {
            return;
        }

        var wall = new Wall(groove, _orientation);
        Lookup<WallRejection> foundRejection = FindRejection(wall);
        if (foundRejection.IsFound)
        {
            PendingWall = null;
            ShowHoveredWall(wall, foundRejection);
            return;
        }

        HoveredWall = null;
        PendingWall = wall;
        HintText = Strings.MatchWallPendingHint;
    }

    public async Task Confirm()
    {
        if (PendingWall is null || !CanAdjust)
        {
            return;
        }

        await _matchPlayViewModel.PlaceWall(PendingWall);
        if (!_matchPlayViewModel.HasNotice)
        {
            return;
        }

        PendingWall = null;
        HintText = Strings.MatchWallChooseHint;
    }

    public void Dispose()
    {
        _matchPlayViewModel.StateChanged -= HandleMatchPlayStateChanged;
    }

    private void HandleMatchPlayStateChanged(object? sender, EventArgs e)
    {
        CanStart = _matchPlayViewModel.CanPlaceWall();
        CanAdjust = !_matchPlayViewModel.IsSending;
        if (IsActive && !_matchPlayViewModel.IsWallTurn())
        {
            Leave();
        }
    }

    private void Leave()
    {
        IsActive = false;
        PendingWall = null;
        HoveredWall = null;
        HintText = string.Empty;
    }

    private void ShowHoveredWall(BoardCoordinates groove)
    {
        var wall = new Wall(groove, _orientation);
        Lookup<WallRejection> foundRejection = FindRejection(wall);
        ShowHoveredWall(wall, foundRejection);
    }

    private Lookup<WallRejection> FindRejection(Wall wall)
    {
        Board board = _matchPlayViewModel.BuildBoard();
        Lookup<WallRejection> foundRejection = WallPolicy.FindRejection(board, wall);
        return foundRejection;
    }

    private void ShowHoveredWall(Wall wall, Lookup<WallRejection> foundRejection)
    {
        HoveredWall = wall;
        IsHoveredWallValid = !foundRejection.IsFound;
        HintText = DescribeHoverHint(foundRejection);
    }

    private string DescribeHoverHint(Lookup<WallRejection> foundRejection)
    {
        if (!foundRejection.IsFound)
        {
            return Strings.MatchWallChooseHint;
        }

        WallRejection rejection = foundRejection.GetValue();
        return _matchPlayViewModel.DescribeWallRejection(rejection.Reason, rejection.BlockedTurnOrder);
    }
}
