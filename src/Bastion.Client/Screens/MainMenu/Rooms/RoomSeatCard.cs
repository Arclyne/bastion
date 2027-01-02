using System;
using Bastion.Client.Controls;
using Bastion.Client.Localization;
using Bastion.Client.Screens.Reports;
using Bastion.Client.Theme;
using Bastion.Domain.Matches;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using Microsoft.Xna.Framework;

namespace Bastion.Client.Screens.MainMenu.Rooms;

public sealed class RoomSeatCard : Panel
{
    private const float WideWidth = 428;
    private const float WideHeight = 120;
    private const float NarrowWidth = 204;
    private const float NarrowHeight = 184;
    private const float CardRadius = 18;
    private const float CardBorderWidth = 1.5f;
    private const float FreeBorderWidth = 2;
    private const float WideAvatarSize = 56;
    private const float NarrowAvatarSize = 50;
    private const float AvatarRingWidth = 3;
    private const float FreeRingWidth = 2;
    private const float PaddingX = 18;
    private const float WideSpacing = 14;
    private const float NarrowSpacing = 8;
    private const float TextSpacing = 7;
    private const float ChipSpacing = 6;
    private const float WideActionWidth = 124;
    private const float NarrowActionWidth = 88;
    private const float WideActionHeight = 36;
    private const float NarrowActionHeight = 32;
    private const float ActionSpacing = 8;

    private static readonly PawnSymbol[] _seatSymbols =
    [
        PawnSymbol.Red,
        PawnSymbol.Green,
        PawnSymbol.Blue,
        PawnSymbol.Yellow,
    ];

    private readonly PrivateRoomViewModel _room;
    private readonly RoomSeatViewModel _seat;
    private readonly ReportDialogViewModel _reportDialog;
    private readonly bool _isWide;

    public RoomSeatCard(
        PrivateRoomViewModel room,
        RoomSeatViewModel seat,
        ReportDialogViewModel reportDialog,
        bool isWide)
    {
        ArgumentNullException.ThrowIfNull(room);
        ArgumentNullException.ThrowIfNull(seat);
        ArgumentNullException.ThrowIfNull(reportDialog);

        _room = room;
        _seat = seat;
        _reportDialog = reportDialog;
        _isWide = isWide;
        BindingContext = seat;
        Width = isWide ? WideWidth : NarrowWidth;
        WidthUnits = DimensionUnitType.Absolute;
        Height = isWide ? WideHeight : NarrowHeight;
        HeightUnits = DimensionUnitType.Absolute;
        Panel takenPanel = CreateTakenSeat();
        Panel freePanel = CreateFreeSeat();
        AddChild(takenPanel);
        AddChild(freePanel);
    }

    private static Panel CreateLayer(string visibilityProperty, RectangleRuntime background)
    {
        var layerPanel = new Panel();
        layerPanel.Dock(Gum.Wireframe.Dock.Fill);
        layerPanel.SetBinding(nameof(IsVisible), visibilityProperty);
        ShapeFactory.InsertBehindContent(layerPanel.Visual, background);
        return layerPanel;
    }

    private static Panel CreateChips()
    {
        var chipsStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = ChipSpacing,
        };
        Panel hostChipPanel = RoomChip.Create(
            nameof(Strings.RoomHostChip),
            TextStyleCatalog.RoomHostChip,
            Palette.RejoinSoft);
        hostChipPanel.SetBinding(nameof(IsVisible), nameof(RoomSeatViewModel.IsHost));
        Panel readyChipPanel = RoomChip.Create(
            nameof(Strings.RoomReadyChip),
            TextStyleCatalog.RoomReadyChip,
            Palette.SuccessSoft);
        readyChipPanel.SetBinding(nameof(IsVisible), nameof(RoomSeatViewModel.IsReady));
        Panel waitingChipPanel = RoomChip.Create(
            nameof(Strings.RoomNotReadyChip),
            TextStyleCatalog.RoomWaitingChip,
            Palette.WarningSoft);
        waitingChipPanel.SetBinding(nameof(IsVisible), nameof(RoomSeatViewModel.IsNotReady));
        Panel invitedChipPanel = RoomChip.Create(
            nameof(Strings.RoomInvitedChip),
            TextStyleCatalog.RoomWaitingChip,
            Palette.InfoSoft);
        invitedChipPanel.SetBinding(nameof(IsVisible), nameof(RoomSeatViewModel.IsInvited));
        Panel awayChipPanel = RoomChip.Create(
            nameof(Strings.RivalAwayDetail),
            TextStyleCatalog.RoomWaitingChip,
            Palette.WarningSoft);
        awayChipPanel.SetBinding(nameof(IsVisible), nameof(RoomSeatViewModel.IsAway));
        chipsStackPanel.AddChild(hostChipPanel);
        chipsStackPanel.AddChild(readyChipPanel);
        chipsStackPanel.AddChild(waitingChipPanel);
        chipsStackPanel.AddChild(invitedChipPanel);
        chipsStackPanel.AddChild(awayChipPanel);
        return WrapRow(chipsStackPanel);
    }

    private static Panel WrapRow(FrameworkElement row)
    {
        var rowPanel = new Panel
        {
            WidthUnits = DimensionUnitType.RelativeToChildren,
            HeightUnits = DimensionUnitType.RelativeToChildren,
        };
        rowPanel.AddChild(row);
        return rowPanel;
    }

    private Panel CreateTakenSeat()
    {
        RectangleRuntime background = ShapeFactory.CreateRounded(Palette.White, CardRadius);
        background.StrokeColor = Palette.Border;
        background.StrokeWidth = CardBorderWidth;
        Panel layerPanel = CreateLayer(nameof(RoomSeatViewModel.IsTaken), background);
        Color seatColor = Palette.GetPawnColor(_seatSymbols[_seat.SeatIndex]);
        float avatarSize = _isWide ? WideAvatarSize : NarrowAvatarSize;
        var avatarView = new AvatarView(avatarSize, seatColor, AvatarRingWidth);
        avatarView.SetBinding(nameof(AvatarView.IconId), nameof(RoomSeatViewModel.IconId));
        avatarView.SetBinding(nameof(AvatarView.Photo), nameof(RoomSeatViewModel.PhotoBytes));
        Label nameLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(RoomSeatViewModel.NameText),
            TextStyleCatalog.RoomSeatName);
        Panel chipsPanel = CreateChips();
        StackPanel actionsStackPanel = CreateActions();
        if (_isWide)
        {
            var textStackPanel = new StackPanel
            {
                Spacing = TextSpacing,
            };
            textStackPanel.AddChild(nameLabel);
            textStackPanel.AddChild(chipsPanel);
            ViewFactory.CenterVertically(textStackPanel);
            AddWideContent(layerPanel, avatarView, textStackPanel);
            actionsStackPanel.Anchor(Gum.Wireframe.Anchor.Right);
            actionsStackPanel.X = -PaddingX;
            layerPanel.AddChild(actionsStackPanel);
            return layerPanel;
        }

        var columnStackPanel = new StackPanel
        {
            Spacing = NarrowSpacing,
        };
        columnStackPanel.AddChild(CenterInColumn(avatarView));
        columnStackPanel.AddChild(CenterInColumn(nameLabel));
        columnStackPanel.AddChild(CenterInColumn(chipsPanel));
        columnStackPanel.AddChild(CenterInColumn(actionsStackPanel));
        ViewFactory.CenterVertically(columnStackPanel);
        layerPanel.AddChild(columnStackPanel);
        return layerPanel;
    }

    private StackPanel CreateActions()
    {
        Button kickButton = CreateActionButton(nameof(Strings.RoomKick), ButtonLookCatalog.Danger);
        kickButton.SetBinding(nameof(IsVisible), nameof(RoomSeatViewModel.IsKickable));
        kickButton.Click += HandleKickClick;
        var actionsStackPanel = new StackPanel
        {
            Orientation = _isWide ? Orientation.Vertical : Orientation.Horizontal,
            Spacing = ActionSpacing,
        };
        if (_reportDialog.CanReport)
        {
            Button reportButton = CreateActionButton(nameof(Strings.ReportPlayer), ButtonLookCatalog.Secondary);
            reportButton.SetBinding(nameof(IsVisible), nameof(RoomSeatViewModel.IsReportable));
            reportButton.Click += HandleReportClick;
            actionsStackPanel.AddChild(reportButton);
        }

        actionsStackPanel.AddChild(kickButton);
        if (_isWide)
        {
            ViewFactory.CenterVertically(actionsStackPanel);
        }

        return actionsStackPanel;
    }

    private Button CreateActionButton(string textKey, ButtonLook buttonLook)
    {
        float width = _isWide ? WideActionWidth : NarrowActionWidth;
        float height = _isWide ? WideActionHeight : NarrowActionHeight;
        Button button = ViewFactory.CreateButton(textKey, width, height);
        ButtonSkin.CreateAndAttach(button, buttonLook);
        return button;
    }

    private void HandleKickClick(object? sender, EventArgs e)
    {
        _room.AskToKick(_seat.Nickname);
    }

    private void HandleReportClick(object? sender, EventArgs e)
    {
        _reportDialog.OpenFromRoom(_seat.Nickname, _room.Code);
    }

    private static void AddWideContent(Panel layerPanel, Panel avatarPanel, StackPanel textStackPanel)
    {
        var rowStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = WideSpacing,
            X = PaddingX,
        };
        ViewFactory.CenterVertically(avatarPanel);
        rowStackPanel.AddChild(avatarPanel);
        rowStackPanel.AddChild(textStackPanel);
        ViewFactory.CenterVertically(rowStackPanel);
        layerPanel.AddChild(rowStackPanel);
    }

    private Panel CenterInColumn(FrameworkElement element)
    {
        ViewFactory.CenterHorizontally(element);
        var rowPanel = new Panel
        {
            Width = Width,
            WidthUnits = DimensionUnitType.Absolute,
            HeightUnits = DimensionUnitType.RelativeToChildren,
        };
        rowPanel.AddChild(element);
        return rowPanel;
    }

    private Panel CreateFreeSeat()
    {
        RectangleRuntime background = ShapeFactory.CreateRounded(Palette.Background, CardRadius);
        background.StrokeColor = Palette.BorderStrong;
        background.StrokeWidth = FreeBorderWidth;
        Panel layerPanel = CreateLayer(nameof(RoomSeatViewModel.IsFree), background);
        float avatarSize = _isWide ? WideAvatarSize : NarrowAvatarSize;
        Panel avatarPanel = ShapeFactory.CreateAvatar(avatarSize, Palette.BorderStrong, FreeRingWidth);
        Label titleLabel = ViewFactory.CreateLabel(nameof(Strings.RoomFreeSeat), TextStyleCatalog.RoomFreeSeat);
        if (!_isWide)
        {
            var columnStackPanel = new StackPanel
            {
                Spacing = NarrowSpacing,
            };
            columnStackPanel.AddChild(CenterInColumn(avatarPanel));
            columnStackPanel.AddChild(CenterInColumn(titleLabel));
            ViewFactory.CenterVertically(columnStackPanel);
            layerPanel.AddChild(columnStackPanel);
            return layerPanel;
        }

        Label hintLabel = ViewFactory.CreateLabel(nameof(Strings.RoomFreeSeatHint), TextStyleCatalog.Hint);
        var textStackPanel = new StackPanel
        {
            Spacing = TextSpacing,
        };
        textStackPanel.AddChild(titleLabel);
        textStackPanel.AddChild(hintLabel);
        ViewFactory.CenterVertically(textStackPanel);
        AddWideContent(layerPanel, avatarPanel, textStackPanel);
        return layerPanel;
    }
}
