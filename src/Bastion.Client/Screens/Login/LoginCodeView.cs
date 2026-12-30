using System;
using Bastion.Client.Controls;
using Bastion.Client.Localization;
using Bastion.Client.Theme;
using Gum.DataTypes;
using Gum.Forms.Controls;
using log4net;

namespace Bastion.Client.Screens.Login;

public sealed class LoginCodeView : ScreenView, IFocusableScreen
{
    private const float CardX = 96;
    private const float CardWidth = 440;
    private const float CardPaddingX = 32;
    private const float CardPaddingTop = 28;
    private const float CardPaddingBottom = 26;
    private const int HorizontalSideCount = 2;
    private const float ContentWidth = CardWidth - (CardPaddingX * HorizontalSideCount);
    private const float SectionSpacing = 16;
    private const float PrimaryButtonHeight = 52;
    private const float SecondaryButtonHeight = 48;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(LoginCodeView));

    private readonly LoginCodeViewModel _viewModel;
    private readonly TextField _codeTextField;

    public LoginCodeView(LoginCodeViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        _viewModel = viewModel;
        BindingContext = viewModel;
        _codeTextField = CreateCodeInput();
        Panel cardPanel = CreateCard();
        Label versionLabel = ViewFactory.CreateVersionLabel();
        AddChild(cardPanel);
        AddChild(versionLabel);
    }

    public void FocusFirstField()
    {
        _codeTextField.IsFocused = true;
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
        cardPanel.Anchor(Gum.Wireframe.Anchor.Left);
        cardPanel.X = CardX;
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
        Label titleLabel = ViewFactory.CreateLabel(nameof(Strings.TwoFactorTitle), TextStyleCatalog.Title);
        Label hintLabel = CreateHint();
        Label timeLeftLabel = CreateTimeLeft();
        StackPanel codeFieldStackPanel = CreateCodeField();
        NoticeBox noticeBox = CreateNotice();
        Button verifyButton = CreateVerifyButton();
        Button emailCodeButton = CreateEmailCodeButton();
        Panel useAppPanel = CreateUseAppButton();
        Button backButton = CreateBackButton();
        contentStackPanel.AddChild(titleLabel);
        contentStackPanel.AddChild(hintLabel);
        contentStackPanel.AddChild(timeLeftLabel);
        contentStackPanel.AddChild(codeFieldStackPanel);
        contentStackPanel.AddChild(noticeBox);
        contentStackPanel.AddChild(verifyButton);
        contentStackPanel.AddChild(emailCodeButton);
        contentStackPanel.AddChild(useAppPanel);
        contentStackPanel.AddChild(backButton);
        return contentStackPanel;
    }

    private static Label CreateHint()
    {
        Label hintLabel = ViewFactory.CreateBoundLabel(
            nameof(LoginCodeViewModel.HintTextKey),
            TextStyleCatalog.DialogMessage,
            ContentWidth);
        return hintLabel;
    }

    private static Label CreateTimeLeft()
    {
        Label timeLeftLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(LoginCodeViewModel.TimeLeftText),
            TextStyleCatalog.Hint,
            ContentWidth);
        timeLeftLabel.SetBinding(nameof(IsVisible), nameof(LoginCodeViewModel.IsInProgress));
        return timeLeftLabel;
    }

    private TextField CreateCodeInput()
    {
        var codeTextField = new TextField
        {
            Placeholder = string.Empty,
            Width = ContentWidth,
            Height = ScreenMetrics.FieldHeight,
        };
        codeTextField.SetBinding(nameof(TextField.Text), nameof(LoginCodeViewModel.Code));
        codeTextField.SetBinding(nameof(TextField.HasError), nameof(LoginCodeViewModel.HasCodeError));
        codeTextField.SetBinding(nameof(IsEnabled), nameof(LoginCodeViewModel.CanVerify));
        SingleLineInput.Attach(codeTextField);
        codeTextField.EditCommitted += HandleVerifyRequested;
        return codeTextField;
    }

    private StackPanel CreateCodeField()
    {
        Label captionLabel = ViewFactory.CreateLabel(nameof(Strings.TwoFactorCodeLabel), TextStyleCatalog.FieldLabel);
        Label missingWarningLabel = ViewFactory.CreateBoundLabel(
            nameof(LoginCodeViewModel.MissingCodeTextKey),
            TextStyleCatalog.FieldError);
        missingWarningLabel.SetBinding(nameof(IsVisible), nameof(LoginCodeViewModel.IsCodeMissing));
        Label malformedWarningLabel = ViewFactory.CreateToggledLabel(
            nameof(Strings.TwoFactorCodeMalformed),
            nameof(LoginCodeViewModel.IsCodeMalformed),
            TextStyleCatalog.FieldError);
        var groupStackPanel = new StackPanel
        {
            Spacing = ScreenMetrics.FieldSpacing,
        };
        groupStackPanel.AddChild(captionLabel);
        groupStackPanel.AddChild(_codeTextField);
        groupStackPanel.AddChild(missingWarningLabel);
        groupStackPanel.AddChild(malformedWarningLabel);
        return groupStackPanel;
    }

    private static NoticeBox CreateNotice()
    {
        var noticeBox = new NoticeBox(ContentWidth);
        noticeBox.SetBinding(nameof(NoticeBox.Tone), nameof(LoginCodeViewModel.NoticeTone));
        noticeBox.SetBinding(nameof(NoticeBox.Title), nameof(LoginCodeViewModel.NoticeTitle));
        noticeBox.SetBinding(nameof(NoticeBox.Message), nameof(LoginCodeViewModel.NoticeMessage));
        noticeBox.SetBinding(nameof(IsVisible), nameof(LoginCodeViewModel.HasNotice));
        return noticeBox;
    }

    private Button CreateVerifyButton()
    {
        Button button = ViewFactory.CreateButton(
            nameof(Strings.TwoFactorVerifyButton),
            ContentWidth,
            PrimaryButtonHeight);
        ButtonSkin.CreateAndAttach(button, ButtonLookCatalog.Primary);
        button.SetBinding(nameof(Button.Text), nameof(LoginCodeViewModel.VerifyButtonTextKey));
        button.SetBinding(nameof(IsEnabled), nameof(LoginCodeViewModel.CanVerify));
        button.Click += HandleVerifyRequested;
        return button;
    }

    private async void HandleVerifyRequested(object? sender, EventArgs e)
    {
        try
        {
            await _viewModel.Verify();
            if (_viewModel.HasNotice && _viewModel.CanVerify)
            {
                FocusFirstField();
            }
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The code could not be sent because the connection is closed.", ex);
        }
    }

    private Button CreateEmailCodeButton()
    {
        Button button = ViewFactory.CreateBoundButton(
            nameof(LoginCodeViewModel.EmailCodeButtonTextKey),
            ContentWidth,
            SecondaryButtonHeight);
        ButtonSkin.CreateAndAttach(button, ButtonLookCatalog.Secondary);
        button.SetBinding(nameof(IsEnabled), nameof(LoginCodeViewModel.CanVerify));
        button.Click += HandleEmailCodeClick;
        return button;
    }

    private async void HandleEmailCodeClick(object? sender, EventArgs e)
    {
        try
        {
            await _viewModel.SendEmailCode();
            if (_viewModel.CanVerify)
            {
                FocusFirstField();
            }
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The email code could not be asked for because the connection is closed.", ex);
        }
    }

    private Panel CreateUseAppButton()
    {
        Button button = ViewFactory.CreateButton(
            nameof(Strings.TwoFactorUseAppButton),
            ContentWidth,
            SecondaryButtonHeight);
        ButtonSkin.CreateAndAttach(button, ButtonLookCatalog.Plain);
        button.SetBinding(nameof(IsEnabled), nameof(LoginCodeViewModel.CanVerify));
        button.Click += HandleUseAppClick;
        Panel buttonPanel = ViewFactory.CreateToggledContainer(button, nameof(LoginCodeViewModel.IsEmailCode));
        return buttonPanel;
    }

    private void HandleUseAppClick(object? sender, EventArgs e)
    {
        _viewModel.UseAuthenticator();
        FocusFirstField();
    }

    private Button CreateBackButton()
    {
        Button button = ViewFactory.CreateButton(
            nameof(Strings.TwoFactorBackToLoginButton),
            ContentWidth,
            SecondaryButtonHeight);
        ButtonSkin.CreateAndAttach(button, ButtonLookCatalog.Secondary);
        button.SetBinding(nameof(IsEnabled), nameof(LoginCodeViewModel.IsIdle));
        button.Click += HandleBackClick;
        return button;
    }

    private void HandleBackClick(object? sender, EventArgs e)
    {
        _viewModel.Cancel();
    }
}
