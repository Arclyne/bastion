using System;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Theme;
using Gum.DataTypes;
using Gum.Forms.Controls;
using log4net;

namespace Bastion.Client.Screens.MainMenu.Rooms.Invitations;

public sealed class RoomInvitationToast : Panel
{
    private const float ToastWidth = 560;
    private const float PaddingX = 18;
    private const float PaddingY = 14;
    private const float TextSpacing = 4;
    private const float ButtonSpacing = 8;
    private const float ActionButtonWidth = 104;
    private const float ActionButtonHeight = 36;
    private const int SideCount = 2;
    private const float ActionsWidth = (ActionButtonWidth * SideCount) + ButtonSpacing;
    private const float TextWidth = ToastWidth - (PaddingX * SideCount) - ActionsWidth - ButtonSpacing;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(RoomInvitationToast));

    private readonly RoomInvitationViewModel _invitation;

    public RoomInvitationToast(RoomInvitationViewModel invitation)
    {
        ArgumentNullException.ThrowIfNull(invitation);

        _invitation = invitation;
        BindingContext = invitation;
        Width = ToastWidth;
        WidthUnits = DimensionUnitType.Absolute;
        Height = PaddingY * SideCount;
        HeightUnits = DimensionUnitType.RelativeToChildren;
        SetBinding(nameof(IsVisible), nameof(RoomInvitationViewModel.IsToastVisible));
        StackPanel textStackPanel = CreateText();
        StackPanel actionsStackPanel = CreateActions();
        AddChild(textStackPanel);
        AddChild(actionsStackPanel);
        CardSkin.Apply(Visual);
    }

    private static StackPanel CreateText()
    {
        Label titleLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(RoomInvitationViewModel.TitleText),
            TextStyleCatalog.NoticeTitle,
            TextWidth);
        Label detailLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(RoomInvitationViewModel.DetailText),
            TextStyleCatalog.Hint,
            TextWidth);
        detailLabel.SetBinding(nameof(IsVisible), nameof(RoomInvitationViewModel.AreActionsVisible));
        Label errorLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(RoomInvitationViewModel.ErrorText),
            TextStyleCatalog.FieldError,
            TextWidth);
        errorLabel.SetBinding(nameof(IsVisible), nameof(RoomInvitationViewModel.HasError));
        var textStackPanel = new StackPanel
        {
            X = PaddingX,
            Y = PaddingY,
            Spacing = TextSpacing,
        };
        textStackPanel.AddChild(titleLabel);
        textStackPanel.AddChild(detailLabel);
        textStackPanel.AddChild(errorLabel);
        return textStackPanel;
    }

    private StackPanel CreateActions()
    {
        Button declineButton = CreateActionButton(nameof(Strings.RoomInvitationDecline), ButtonLookCatalog.Secondary);
        declineButton.Click += HandleDeclineClick;
        Button acceptButton = CreateActionButton(nameof(Strings.RoomInvitationAccept), ButtonLookCatalog.Primary);
        acceptButton.Click += HandleAcceptClick;
        var actionsStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = ButtonSpacing,
        };
        actionsStackPanel.AddChild(declineButton);
        actionsStackPanel.AddChild(acceptButton);
        actionsStackPanel.Anchor(Gum.Wireframe.Anchor.Right);
        actionsStackPanel.X = -PaddingX;
        actionsStackPanel.SetBinding(nameof(IsVisible), nameof(RoomInvitationViewModel.AreActionsVisible));
        return actionsStackPanel;
    }

    private static Button CreateActionButton(string textKey, ButtonLook buttonLook)
    {
        Button button = ViewFactory.CreateButton(textKey, ActionButtonWidth, ActionButtonHeight);
        ButtonSkin.CreateAndAttach(button, buttonLook);
        button.SetBinding(nameof(IsEnabled), nameof(RoomInvitationViewModel.CanAnswer));
        return button;
    }

    private static async Task RunSafely(Task task)
    {
        try
        {
            await task;
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The challenge toast could not respond because the connection is closed.", ex);
        }
    }

    private void HandleDeclineClick(object? sender, EventArgs e)
    {
        _ = RunSafely(_invitation.Decline());
    }

    private void HandleAcceptClick(object? sender, EventArgs e)
    {
        _ = RunSafely(_invitation.Accept());
    }
}
