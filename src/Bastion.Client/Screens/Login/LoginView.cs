using System;
using Bastion.Client.Controls;
using Bastion.Client.Localization;
using Bastion.Client.Theme;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.Forms.Input;
using log4net;

namespace Bastion.Client.Screens.Login;

public sealed class LoginView : ScreenView, IDismissibleScreen, IFocusableScreen
{
    private const float ContentWidth = EntranceMetrics.ColumnWidth;
    private const float LogoSize = 64;
    private const float BrandSpacing = 16;
    private const float BrandTextSpacing = 6;
    private const float BrandBottomGap = 10;
    private const float RevealButtonSpacing = 8;
    private const float PasswordInputWidth = ContentWidth - ScreenMetrics.FieldHeight - RevealButtonSpacing;
    private const float PrimaryButtonHeight = 52;
    private const float SecondaryButtonHeight = 48;
    private const float SecondaryButtonSpacing = 12;
    private const int SecondaryButtonsPerRow = 2;
    private const float SecondaryButtonWidth = (ContentWidth - SecondaryButtonSpacing) / SecondaryButtonsPerRow;
    private const float LanguagePickerWidth = 170;
    private const float LanguagePickerHeight = ScreenMetrics.MenuPillHeight;
    private const float LanguagePickerRightOffset =
        ScreenMetrics.MarginX + ScreenMetrics.ExitPillWidth + ScreenMetrics.MenuPillSpacing;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(LoginView));

    private readonly LoginViewModel _viewModel;
    private readonly TextField _identifierTextField;
    private readonly PasswordField _maskedPasswordField;
    private readonly TextField _revealedPasswordTextField;

    public LoginView(LoginViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        _viewModel = viewModel;
        BindingContext = viewModel;
        _identifierTextField = CreateIdentifierInput();
        _maskedPasswordField = CreateMaskedPasswordInput();
        _revealedPasswordTextField = CreateRevealedPasswordInput();
        KeepInputsInOneLine();
        ListenToKeyboard();
        StackPanel columnStackPanel = CreateColumn();
        LanguagePicker languagePicker = CreateLanguagePicker();
        Button exitButton = CreateExitButton();
        Label versionLabel = ViewFactory.CreateVersionLabel();
        AddChild(columnStackPanel);
        AddChild(languagePicker);
        AddChild(exitButton);
        AddChild(versionLabel);
        EntranceBackdrop.Apply(Visual);
        var serverFailureDialogView = new ServerFailureDialogView(HandleRetryClick, HandleDialogDismissed);
        AddDialog(serverFailureDialogView, viewModel, nameof(LoginViewModel.IsDialogOpen));
        ChoiceDialogView guestNoticeDialogView = CreateGuestNoticeDialog();
        AddDialog(guestNoticeDialogView, viewModel, nameof(LoginViewModel.IsGuestNoticeOpen));
    }

    public override SceneBackdrop Backdrop => SceneBackdrop.Entrance;

    public void DismissTopmost()
    {
        if (!_viewModel.HasOpenDialog())
        {
            return;
        }

        _viewModel.CloseOpenDialog();
        FocusFirstField();
    }

    public void FocusFirstField()
    {
        if (_viewModel.Identifier.Length == 0)
        {
            _identifierTextField.IsFocused = true;
            return;
        }

        FocusPassword();
    }

    private void FocusFirstFieldWhenRejected()
    {
        if (_viewModel.HasNotice)
        {
            FocusFirstField();
        }
    }

    private void KeepInputsInOneLine()
    {
        SingleLineInput.Attach(_identifierTextField);
        SingleLineInput.Attach(_revealedPasswordTextField);
    }

    private void ListenToKeyboard()
    {
        _identifierTextField.KeyDown += HandleIdentifierKeyDown;
        _maskedPasswordField.KeyDown += HandlePasswordKeyDown;
        _revealedPasswordTextField.KeyDown += HandlePasswordKeyDown;
        _identifierTextField.EditCommitted += HandleLogInRequested;
        _maskedPasswordField.EditCommitted += HandleLogInRequested;
        _revealedPasswordTextField.EditCommitted += HandleLogInRequested;
    }

    private void HandleIdentifierKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Keys.Tab)
        {
            FocusPassword();
        }
    }

    private void HandlePasswordKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Keys.Tab)
        {
            _identifierTextField.IsFocused = true;
        }
    }

    private void FocusPassword()
    {
        TextBoxBase shownPasswordInput = _viewModel.IsPasswordRevealed
            ? _revealedPasswordTextField
            : _maskedPasswordField;
        shownPasswordInput.IsFocused = true;
    }

    private StackPanel CreateColumn()
    {
        var columnStackPanel = new StackPanel
        {
            Width = ContentWidth,
            WidthUnits = DimensionUnitType.Absolute,
            Spacing = EntranceMetrics.ColumnSpacing,
        };
        columnStackPanel.Anchor(Gum.Wireframe.Anchor.Left);
        columnStackPanel.X = EntranceMetrics.ColumnX;
        Panel brandPanel = CreateBrand();
        StackPanel identifierFieldStackPanel = CreateIdentifierField();
        StackPanel passwordFieldStackPanel = CreatePasswordField();
        NoticeBox noticeBox = CreateNotice();
        Button logInButton = CreateLogInButton();
        Label noAccountLabel = ViewFactory.CreateLabel(nameof(Strings.LoginNoAccount), TextStyleCatalog.Divider);
        StackPanel accountlessEntryStackPanel = CreateAccountlessEntryButtons();
        Label twoFactorHintLabel = CreateTwoFactorHint();
        columnStackPanel.AddChild(brandPanel);
        columnStackPanel.AddChild(identifierFieldStackPanel);
        columnStackPanel.AddChild(passwordFieldStackPanel);
        columnStackPanel.AddChild(noticeBox);
        columnStackPanel.AddChild(logInButton);
        columnStackPanel.AddChild(noAccountLabel);
        columnStackPanel.AddChild(accountlessEntryStackPanel);
        columnStackPanel.AddChild(twoFactorHintLabel);
        return columnStackPanel;
    }

    private static Panel CreateBrand()
    {
        var namesStackPanel = new StackPanel
        {
            Spacing = BrandTextSpacing,
        };
        Label appNameLabel = ViewFactory.CreateLabel(nameof(Strings.AppName), TextStyleCatalog.EntranceTitle);
        Label taglineLabel = ViewFactory.CreateLabel(nameof(Strings.LoginTagline), TextStyleCatalog.EntranceTagline);
        namesStackPanel.AddChild(appNameLabel);
        namesStackPanel.AddChild(taglineLabel);

        var brandStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = BrandSpacing,
        };
        Panel logoPanel = EntranceArt.CreateLogo(LogoSize);
        brandStackPanel.AddChild(logoPanel);
        brandStackPanel.AddChild(namesStackPanel);

        var brandPanel = new Panel
        {
            WidthUnits = DimensionUnitType.RelativeToChildren,
            Height = BrandBottomGap,
            HeightUnits = DimensionUnitType.RelativeToChildren,
        };
        brandPanel.AddChild(brandStackPanel);
        return brandPanel;
    }

    private static LanguagePicker CreateLanguagePicker()
    {
        var languagePicker = new LanguagePicker(LanguagePickerWidth, LanguagePickerHeight);
        languagePicker.SetBinding(nameof(LanguagePicker.Items), nameof(LoginViewModel.Languages));
        languagePicker.SetBinding(nameof(LanguagePicker.SelectedObject), nameof(LoginViewModel.SelectedLanguage));
        BindEnabledToIdle(languagePicker);
        languagePicker.Anchor(Gum.Wireframe.Anchor.TopRight);
        languagePicker.X = -LanguagePickerRightOffset;
        languagePicker.Y = ScreenMetrics.MarginY;
        return languagePicker;
    }

    private Button CreateExitButton()
    {
        Button button = ViewFactory.CreateButton(
            nameof(Strings.CommonExitButton),
            ScreenMetrics.ExitPillWidth,
            ScreenMetrics.MenuPillHeight);
        ButtonSkin.CreateAndAttach(button, ButtonLookCatalog.Pill);
        button.Anchor(Gum.Wireframe.Anchor.TopRight);
        button.X = -ScreenMetrics.MarginX;
        button.Y = ScreenMetrics.MarginY;
        button.Click += (_, _) => _viewModel.ExitGame();
        return button;
    }

    private static void BindEnabledToIdle(FrameworkElement control)
    {
        control.SetBinding(nameof(IsEnabled), nameof(LoginViewModel.IsIdle));
    }

    private static TextField CreateIdentifierInput()
    {
        var inputTextField = new TextField
        {
            Placeholder = nameof(Strings.LoginIdentifierPlaceholder),
            Width = ContentWidth,
            Height = ScreenMetrics.FieldHeight,
        };
        inputTextField.SetBinding(nameof(TextField.Text), nameof(LoginViewModel.Identifier));
        inputTextField.SetBinding(nameof(TextField.HasError), nameof(LoginViewModel.HasIdentifierError));
        BindEnabledToIdle(inputTextField);
        return inputTextField;
    }

    private StackPanel CreateIdentifierField()
    {
        Label missingWarningLabel = ViewFactory.CreateToggledLabel(
            nameof(Strings.LoginIdentifierRequired),
            nameof(LoginViewModel.IsIdentifierMissing),
            TextStyleCatalog.FieldError);
        Label malformedWarningLabel = ViewFactory.CreateToggledLabel(
            nameof(Strings.LoginIdentifierMalformed),
            nameof(LoginViewModel.IsIdentifierMalformed),
            TextStyleCatalog.FieldError);
        return CreateFieldGroup(
            nameof(Strings.LoginIdentifierLabel),
            _identifierTextField,
            missingWarningLabel,
            malformedWarningLabel);
    }

    private static StackPanel CreateFieldGroup(string captionKey, FrameworkElement input, params Label[] warnings)
    {
        var groupStackPanel = new StackPanel
        {
            Spacing = ScreenMetrics.FieldSpacing,
        };
        Label captionLabel = ViewFactory.CreateLabel(captionKey, TextStyleCatalog.FieldLabel);
        groupStackPanel.AddChild(captionLabel);
        groupStackPanel.AddChild(input);
        foreach (Label warningLabel in warnings)
        {
            groupStackPanel.AddChild(warningLabel);
        }

        return groupStackPanel;
    }

    private StackPanel CreatePasswordField()
    {
        StackPanel inputsStackPanel = CreatePasswordInputs();
        Label warningLabel = ViewFactory.CreateToggledLabel(
            nameof(Strings.LoginPasswordRequired),
            nameof(LoginViewModel.IsPasswordMissing),
            TextStyleCatalog.FieldError);
        return CreateFieldGroup(nameof(Strings.LoginPasswordLabel), inputsStackPanel, warningLabel);
    }

    private static PasswordField CreateMaskedPasswordInput()
    {
        var maskedInputPasswordField = new PasswordField
        {
            Placeholder = string.Empty,
            Width = PasswordInputWidth,
            Height = ScreenMetrics.FieldHeight,
        };
        maskedInputPasswordField.SetBinding(nameof(PasswordField.Password), nameof(LoginViewModel.Password));
        maskedInputPasswordField.SetBinding(nameof(PasswordField.HasError), nameof(LoginViewModel.IsPasswordMissing));
        maskedInputPasswordField.SetBinding(nameof(IsVisible), nameof(LoginViewModel.IsPasswordMasked));
        BindEnabledToIdle(maskedInputPasswordField);
        return maskedInputPasswordField;
    }

    private static TextField CreateRevealedPasswordInput()
    {
        var revealedInputTextField = new TextField
        {
            Placeholder = string.Empty,
            Width = PasswordInputWidth,
            Height = ScreenMetrics.FieldHeight,
        };
        revealedInputTextField.SetBinding(nameof(TextField.Text), nameof(LoginViewModel.Password));
        revealedInputTextField.SetBinding(nameof(TextField.HasError), nameof(LoginViewModel.IsPasswordMissing));
        revealedInputTextField.SetBinding(nameof(IsVisible), nameof(LoginViewModel.IsPasswordRevealed));
        BindEnabledToIdle(revealedInputTextField);
        return revealedInputTextField;
    }

    private StackPanel CreatePasswordInputs()
    {
        var revealToggle = new RevealToggle(ScreenMetrics.FieldHeight);
        revealToggle.SetBinding(nameof(RevealToggle.IsChecked), nameof(LoginViewModel.IsPasswordRevealed));
        BindEnabledToIdle(revealToggle);

        var rowStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = RevealButtonSpacing,
        };
        rowStackPanel.AddChild(_maskedPasswordField);
        rowStackPanel.AddChild(_revealedPasswordTextField);
        rowStackPanel.AddChild(revealToggle);
        return rowStackPanel;
    }

    private static NoticeBox CreateNotice()
    {
        var noticeBox = new NoticeBox(ContentWidth);
        noticeBox.SetBinding(nameof(NoticeBox.Tone), nameof(LoginViewModel.NoticeTone));
        noticeBox.SetBinding(nameof(NoticeBox.Title), nameof(LoginViewModel.NoticeTitle));
        noticeBox.SetBinding(nameof(NoticeBox.Message), nameof(LoginViewModel.NoticeMessage));
        noticeBox.SetBinding(nameof(IsVisible), nameof(LoginViewModel.HasNotice));
        return noticeBox;
    }

    private Button CreateLogInButton()
    {
        Button button = ViewFactory.CreateButton(nameof(Strings.LoginButton), ContentWidth, PrimaryButtonHeight);
        ButtonSkin.CreateAndAttach(button, ButtonLookCatalog.Primary);
        button.SetBinding(nameof(Button.Text), nameof(LoginViewModel.LogInButtonTextKey));
        button.Click += HandleLogInRequested;
        return button;
    }

    private async void HandleLogInRequested(object? sender, EventArgs e)
    {
        try
        {
            await _viewModel.LogIn();
            FocusFirstFieldWhenRejected();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The login could not be completed because the connection is closed.", ex);
        }
    }

    private StackPanel CreateAccountlessEntryButtons()
    {
        Button createAccountButton = CreateSecondaryButton(nameof(Strings.LoginCreateAccountButton));
        createAccountButton.Click += (_, _) => _viewModel.OpenRegistration();
        Button guestButton = CreateSecondaryButton(nameof(Strings.LoginGuestButton));
        guestButton.Click += (_, _) => _viewModel.AskToEnterAsGuest();
        var rowStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = SecondaryButtonSpacing,
        };
        rowStackPanel.AddChild(createAccountButton);
        rowStackPanel.AddChild(guestButton);
        return rowStackPanel;
    }

    private static Button CreateSecondaryButton(string textKey)
    {
        Button button = ViewFactory.CreateButton(textKey, SecondaryButtonWidth, SecondaryButtonHeight);
        ButtonSkin.CreateAndAttach(button, ButtonLookCatalog.Secondary);
        BindEnabledToIdle(button);
        return button;
    }

    private static Label CreateTwoFactorHint()
    {
        Label hintLabel = ViewFactory.CreateLabel(nameof(Strings.LoginTwoFactorHint), TextStyleCatalog.Hint);
        ViewFactory.SetFixedWidth(hintLabel, ContentWidth);
        return hintLabel;
    }

    private ChoiceDialogView CreateGuestNoticeDialog()
    {
        Label titleLabel = ViewFactory.CreateLabel(
            nameof(Strings.GuestNoticeTitle),
            TextStyleCatalog.DialogTitle,
            DialogMetrics.ContentWidth);
        Label messageLabel = ViewFactory.CreateLabel(
            nameof(Strings.GuestNoticeMessage),
            TextStyleCatalog.DialogMessage,
            DialogMetrics.ContentWidth);
        var guestNoticeDialogView = new ChoiceDialogView(titleLabel, messageLabel);
        guestNoticeDialogView.AddChoice(
            nameof(Strings.CommonContinueButton),
            ButtonLookCatalog.Primary,
            HandleGuestContinueClick);
        guestNoticeDialogView.AddChoice(
            nameof(Strings.CommonCancelButton),
            ButtonLookCatalog.Secondary,
            HandleDialogDismissed);
        return guestNoticeDialogView;
    }

    private void HandleDialogDismissed(object? sender, EventArgs e)
    {
        DismissTopmost();
    }

    private async void HandleRetryClick(object? sender, EventArgs e)
    {
        try
        {
            await _viewModel.RetryLogIn();
            FocusFirstFieldWhenRejected();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The login retry could not be completed because the connection is closed.", ex);
        }
    }

    private async void HandleGuestContinueClick(object? sender, EventArgs e)
    {
        try
        {
            await _viewModel.ConfirmGuestEntry();
            FocusFirstFieldWhenRejected();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The guest entry could not be completed because the connection is closed.", ex);
        }
    }
}
