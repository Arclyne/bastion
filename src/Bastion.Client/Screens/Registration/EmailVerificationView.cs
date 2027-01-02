using System;
using Bastion.Client.Controls;
using Bastion.Client.Localization;
using Bastion.Client.Theme;
using Gum.DataTypes;
using Gum.Forms.Controls;
using log4net;

namespace Bastion.Client.Screens.Registration;

public sealed class EmailVerificationView : ScreenView, IDismissibleScreen, IFocusableScreen
{
    private const float CardMarginTop = 96;
    private const float CardWidth = 460;
    private const float CardPaddingX = 32;
    private const float CardPaddingTop = 28;
    private const float CardPaddingBottom = 26;
    private const int HorizontalSideCount = 2;
    private const float ContentWidth = CardWidth - (CardPaddingX * HorizontalSideCount);
    private const float SectionSpacing = 16;
    private const float FieldSpacing = 7;
    private const float FieldHeight = 50;
    private const float PrimaryButtonHeight = 52;
    private const float SecondaryButtonHeight = 48;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(EmailVerificationView));

    private readonly EmailVerificationViewModel _viewModel;
    private readonly TextField _codeTextField;

    public EmailVerificationView(EmailVerificationViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        _viewModel = viewModel;
        BindingContext = viewModel;
        _codeTextField = CreateCodeInput();
        Panel cardPanel = CreateCard();
        AddChild(cardPanel);
        ChoiceDialogView failureDialogView = CreateFailureDialog();
        AddDialog(failureDialogView, viewModel, nameof(EmailVerificationViewModel.IsDialogOpen));
    }

    public void DismissTopmost()
    {
        CloseDialog();
    }

    public void FocusFirstField()
    {
        bool isReady = IsOnScreen() && _viewModel.IsIdle && !_viewModel.IsDialogOpen;
        if (isReady)
        {
            _codeTextField.IsFocused = true;
        }
    }

    private void CloseDialog()
    {
        _viewModel.CloseDialog();
        FocusFirstField();
    }

    private Panel CreateCard()
    {
        var cardPanel = new Panel
        {
            Width = CardWidth,
            WidthUnits = DimensionUnitType.Absolute,
            Height = CardPaddingBottom,
            HeightUnits = DimensionUnitType.RelativeToChildren,
        };
        cardPanel.Anchor(Gum.Wireframe.Anchor.Top);
        cardPanel.Y = CardMarginTop;
        StackPanel contentStackPanel = CreateCardContent();
        cardPanel.AddChild(contentStackPanel);
        CardSkin.Apply(cardPanel.Visual);
        return cardPanel;
    }

    private StackPanel CreateCardContent()
    {
        var contentStackPanel = new StackPanel
        {
            X = CardPaddingX,
            Y = CardPaddingTop,
            Width = ContentWidth,
            WidthUnits = DimensionUnitType.Absolute,
            Spacing = SectionSpacing,
        };
        Label titleLabel = ViewFactory.CreateLabel(nameof(Strings.VerificationTitle), TextStyleCatalog.Title);
        Label introLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(EmailVerificationViewModel.IntroMessage),
            TextStyleCatalog.DialogMessage,
            ContentWidth);
        StackPanel codeFieldStackPanel = CreateCodeField();
        NoticeBox noticeBox = CreateNotice();
        Button verifyButton = CreateVerifyButton();
        Button resendButton = CreateResendButton();
        Button laterButton = CreateLaterButton();
        contentStackPanel.AddChild(titleLabel);
        contentStackPanel.AddChild(introLabel);
        contentStackPanel.AddChild(codeFieldStackPanel);
        contentStackPanel.AddChild(noticeBox);
        contentStackPanel.AddChild(verifyButton);
        contentStackPanel.AddChild(resendButton);
        contentStackPanel.AddChild(laterButton);
        return contentStackPanel;
    }

    private TextField CreateCodeInput()
    {
        var codeTextField = new TextField
        {
            Placeholder = string.Empty,
            Width = ContentWidth,
            Height = FieldHeight,
        };
        codeTextField.SetBinding(nameof(TextField.Text), nameof(EmailVerificationViewModel.Code));
        codeTextField.SetBinding(nameof(TextField.HasError), nameof(EmailVerificationViewModel.IsCodeMalformed));
        BindEnabledToIdle(codeTextField);
        SingleLineInput.Attach(codeTextField);
        codeTextField.EditCommitted += HandleVerifyRequested;
        return codeTextField;
    }

    private StackPanel CreateCodeField()
    {
        Label captionLabel = ViewFactory.CreateLabel(
            nameof(Strings.VerificationCodeLabel),
            TextStyleCatalog.FieldLabel);
        Label malformedLabel = ViewFactory.CreateToggledLabel(
            nameof(Strings.VerificationCodeMalformed),
            nameof(EmailVerificationViewModel.IsCodeMalformed),
            TextStyleCatalog.FieldError);
        var groupStackPanel = new StackPanel
        {
            Spacing = FieldSpacing,
        };
        groupStackPanel.AddChild(captionLabel);
        groupStackPanel.AddChild(_codeTextField);
        groupStackPanel.AddChild(malformedLabel);
        return groupStackPanel;
    }

    private static void BindEnabledToIdle(FrameworkElement control)
    {
        control.SetBinding(nameof(IsEnabled), nameof(EmailVerificationViewModel.IsIdle));
    }

    private static NoticeBox CreateNotice()
    {
        var noticeBox = new NoticeBox(ContentWidth);
        noticeBox.SetBinding(nameof(NoticeBox.Tone), nameof(EmailVerificationViewModel.NoticeTone));
        noticeBox.SetBinding(nameof(NoticeBox.Title), nameof(EmailVerificationViewModel.NoticeTitle));
        noticeBox.SetBinding(nameof(NoticeBox.Message), nameof(EmailVerificationViewModel.NoticeMessage));
        noticeBox.SetBinding(nameof(IsVisible), nameof(EmailVerificationViewModel.HasNotice));
        return noticeBox;
    }

    private Button CreateVerifyButton()
    {
        Button button = ViewFactory.CreateButton(
            nameof(Strings.VerificationVerifyButton),
            ContentWidth,
            PrimaryButtonHeight);
        ButtonSkin.CreateAndAttach(button, ButtonLookCatalog.Primary);
        BindEnabledToIdle(button);
        button.Click += HandleVerifyRequested;
        return button;
    }

    private async void HandleVerifyRequested(object? sender, EventArgs e)
    {
        if (_viewModel.IsDialogOpen)
        {
            return;
        }

        try
        {
            await _viewModel.Verify();
            FocusFirstField();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The code could not be checked because the connection is closed.", ex);
        }
    }

    private Button CreateResendButton()
    {
        Button button = ViewFactory.CreateButton(
            nameof(Strings.VerificationResendButton),
            ContentWidth,
            SecondaryButtonHeight);
        ButtonSkin.CreateAndAttach(button, ButtonLookCatalog.Secondary);
        BindEnabledToIdle(button);
        button.Click += HandleResendClick;
        return button;
    }

    private async void HandleResendClick(object? sender, EventArgs e)
    {
        try
        {
            await _viewModel.ResendCode();
            FocusFirstField();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("A new code could not be requested because the connection is closed.", ex);
        }
    }

    private Button CreateLaterButton()
    {
        Button button = ViewFactory.CreateButton(
            nameof(Strings.VerificationLaterButton),
            ContentWidth,
            SecondaryButtonHeight);
        ButtonSkin.CreateAndAttach(button, ButtonLookCatalog.Secondary);
        BindEnabledToIdle(button);
        button.Click += (_, _) => _viewModel.VerifyLater();
        return button;
    }

    private ChoiceDialogView CreateFailureDialog()
    {
        Label titleLabel = ViewFactory.CreateBoundLabel(
            nameof(EmailVerificationViewModel.DialogTitleKey),
            TextStyleCatalog.DialogTitle,
            DialogMetrics.ContentWidth);
        Label messageLabel = ViewFactory.CreateBoundLabel(
            nameof(EmailVerificationViewModel.DialogMessageKey),
            TextStyleCatalog.DialogMessage,
            DialogMetrics.ContentWidth);
        var failureDialogView = new ChoiceDialogView(titleLabel, messageLabel);
        Button retryButton = failureDialogView.AddChoice(
            nameof(Strings.CommonRetryButton),
            ButtonLookCatalog.Primary,
            HandleRetryClick);
        retryButton.SetBinding(nameof(IsVisible), nameof(EmailVerificationViewModel.CanRetry));
        failureDialogView.AddChoice(
            nameof(Strings.CommonAcceptButton),
            ButtonLookCatalog.Secondary,
            (_, _) => CloseDialog());
        return failureDialogView;
    }

    private async void HandleRetryClick(object? sender, EventArgs e)
    {
        try
        {
            await _viewModel.RetryRequest();
            FocusFirstField();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The request could not be retried because the connection is closed.", ex);
        }
    }
}
