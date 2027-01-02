using System;
using System.ComponentModel;
using Bastion.Client.Controls;
using Bastion.Client.Localization;
using Bastion.Client.Theme;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using log4net;
using Microsoft.Xna.Framework.Graphics;

namespace Bastion.Client.Screens.MainMenu.Security;

public sealed class TwoFactorSettingsDialogView : DialogCard
{
    private const float HalvingDivisor = 2;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(TwoFactorSettingsDialogView));

    private readonly TwoFactorSettingsViewModel _viewModel;
    private readonly PasswordField _passwordField;
    private readonly TextField _codeTextField;
    private readonly InputChain _passwordInputChain;
    private readonly InputChain _codeInputChain;
    private readonly SpriteRuntime _qrCodeSprite;
    private Texture2D? _qrCodeTexture;

    public TwoFactorSettingsDialogView(TwoFactorSettingsViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        _viewModel = viewModel;
        BindingContext = viewModel;
        _passwordField = CreatePasswordInput();
        _codeTextField = CreateCodeInput();
        _passwordInputChain = new InputChain(_passwordField);
        _passwordInputChain.Committed += HandleContinueRequested;
        _codeInputChain = new InputChain(_codeTextField);
        _codeInputChain.Committed += HandleVerifyRequested;
        Anchor(Gum.Wireframe.Anchor.Center);
        _qrCodeSprite = new SpriteRuntime
        {
            WidthUnits = DimensionUnitType.Absolute,
            HeightUnits = DimensionUnitType.Absolute,
        };
        Label titleLabel = ViewFactory.CreateLabel(nameof(Strings.TwoFactorTitle), TextStyleCatalog.DialogTitle);
        Panel passwordPanel = CreatePasswordStep();
        passwordPanel.Visual.VisibleChanged += HandlePasswordPanelVisibleChanged;
        Panel codePanel = CreateCodeStep();
        NoticeBox noticeBox = CreateNotice();
        Content.AddChild(titleLabel);
        Content.AddChild(passwordPanel);
        Content.AddChild(codePanel);
        Content.AddChild(noticeBox);
        _viewModel.PropertyChanged += HandleViewModelPropertyChanged;
    }

    private static PasswordField CreatePasswordInput()
    {
        var passwordField = new PasswordField
        {
            Placeholder = string.Empty,
            Width = DialogMetrics.ContentWidth,
            Height = ScreenMetrics.FieldHeight,
        };
        passwordField.SetBinding(nameof(PasswordField.Password), nameof(TwoFactorSettingsViewModel.Password));
        passwordField.SetBinding(nameof(PasswordField.HasError), nameof(TwoFactorSettingsViewModel.IsPasswordMissing));
        passwordField.SetBinding(nameof(IsEnabled), nameof(TwoFactorSettingsViewModel.IsIdle));
        return passwordField;
    }

    private static TextField CreateCodeInput()
    {
        var codeTextField = new TextField
        {
            Placeholder = string.Empty,
            Width = DialogMetrics.ContentWidth,
            Height = ScreenMetrics.FieldHeight,
        };
        codeTextField.SetBinding(nameof(TextField.Text), nameof(TwoFactorSettingsViewModel.Code));
        codeTextField.SetBinding(nameof(TextField.HasError), nameof(TwoFactorSettingsViewModel.HasCodeError));
        codeTextField.SetBinding(nameof(IsEnabled), nameof(TwoFactorSettingsViewModel.IsIdle));
        SingleLineInput.Attach(codeTextField);
        return codeTextField;
    }

    private static StackPanel CreateSection(params FrameworkElement[] elements)
    {
        var sectionStackPanel = new StackPanel
        {
            Spacing = DialogMetrics.SectionSpacing,
        };
        foreach (FrameworkElement element in elements)
        {
            sectionStackPanel.AddChild(element);
        }

        return sectionStackPanel;
    }

    private Panel CreatePasswordStep()
    {
        Label explanationLabel = ViewFactory.CreateBoundLabel(
            nameof(TwoFactorSettingsViewModel.ExplanationTextKey),
            TextStyleCatalog.DialogMessage,
            DialogMetrics.ContentWidth);
        Label warningLabel = ViewFactory.CreateToggledLabel(
            nameof(Strings.TwoFactorPasswordRequired),
            nameof(TwoFactorSettingsViewModel.IsPasswordMissing),
            TextStyleCatalog.FieldError);
        StackPanel fieldStackPanel = CreateField(nameof(Strings.TwoFactorPasswordLabel), _passwordField, warningLabel);
        Button continueButton = CreateDialogButton(
            nameof(Strings.TwoFactorContinueButton),
            ButtonLookCatalog.Primary);
        StackPanel buttonsStackPanel = CreateStepButtons(continueButton, HandleContinueRequested);
        StackPanel passwordStackPanel = CreateSection(explanationLabel, fieldStackPanel, buttonsStackPanel);
        return ViewFactory.CreateToggledContainer(passwordStackPanel, nameof(TwoFactorSettingsViewModel.IsPasswordStep));
    }

    private static StackPanel CreateField(string captionKey, FrameworkElement input, params Label[] warningLabels)
    {
        Label captionLabel = ViewFactory.CreateLabel(captionKey, TextStyleCatalog.FieldLabel);
        var fieldStackPanel = new StackPanel
        {
            Spacing = ScreenMetrics.FieldSpacing,
        };
        fieldStackPanel.AddChild(captionLabel);
        fieldStackPanel.AddChild(input);
        foreach (Label warningLabel in warningLabels)
        {
            fieldStackPanel.AddChild(warningLabel);
        }

        return fieldStackPanel;
    }

    private StackPanel CreateStepButtons(Button confirmButton, EventHandler handleConfirmClick)
    {
        Button cancelButton = CreateDialogButton(nameof(Strings.CommonCancelButton), ButtonLookCatalog.Secondary);
        cancelButton.SetBinding(nameof(IsEnabled), nameof(TwoFactorSettingsViewModel.IsIdle));
        cancelButton.Click += HandleCancelClick;

        confirmButton.SetBinding(nameof(IsEnabled), nameof(TwoFactorSettingsViewModel.IsIdle));
        confirmButton.Click += handleConfirmClick;

        var rowStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = DialogMetrics.ButtonSpacing,
        };
        rowStackPanel.AddChild(cancelButton);
        rowStackPanel.AddChild(confirmButton);
        return rowStackPanel;
    }

    private void HandleCancelClick(object? sender, EventArgs e)
    {
        _viewModel.Cancel();
    }

    private async void HandleContinueRequested(object? sender, EventArgs e)
    {
        try
        {
            await _viewModel.ConfirmPassword();
            FocusCurrentField();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The password could not be sent because the connection is closed.", ex);
        }
    }

    private void HandlePasswordPanelVisibleChanged(object? sender, EventArgs e)
    {
        FocusCurrentField();
    }

    private void FocusCurrentField()
    {
        if (_viewModel.IsPasswordStep)
        {
            _passwordInputChain.FocusFirst();
            return;
        }

        if (_viewModel.IsCodeStep)
        {
            _codeInputChain.FocusFirst();
        }
    }

    private Panel CreateCodeStep()
    {
        Label hintLabel = ViewFactory.CreateBoundLabel(
            nameof(TwoFactorSettingsViewModel.CodeHintTextKey),
            TextStyleCatalog.DialogMessage,
            DialogMetrics.ContentWidth);
        Panel qrCodePanel = CreateQrCode();
        Label manualKeyLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(TwoFactorSettingsViewModel.ManualEntryKeyText),
            TextStyleCatalog.Hint,
            DialogMetrics.ContentWidth);
        manualKeyLabel.SetBinding(nameof(IsVisible), nameof(TwoFactorSettingsViewModel.ShowsQrCode));
        Label warningLabel = ViewFactory.CreateBoundLabel(
            nameof(TwoFactorSettingsViewModel.MissingCodeTextKey),
            TextStyleCatalog.FieldError);
        warningLabel.SetBinding(nameof(IsVisible), nameof(TwoFactorSettingsViewModel.IsCodeMissing));
        Label malformedWarningLabel = ViewFactory.CreateToggledLabel(
            nameof(Strings.TwoFactorCodeMalformed),
            nameof(TwoFactorSettingsViewModel.IsCodeMalformed),
            TextStyleCatalog.FieldError);
        StackPanel fieldStackPanel = CreateField(
            nameof(Strings.TwoFactorCodeLabel),
            _codeTextField,
            warningLabel,
            malformedWarningLabel);
        Label timeLeftLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(TwoFactorSettingsViewModel.TimeLeftText),
            TextStyleCatalog.Hint,
            DialogMetrics.ContentWidth);
        Panel emailCodePanel = CreateEmailCodeButton();
        Panel useAppPanel = CreateUseAppButton();
        Button confirmButton = ViewFactory.CreateBoundButton(
            nameof(TwoFactorSettingsViewModel.ConfirmCodeButtonTextKey),
            DialogMetrics.ButtonWidth,
            DialogMetrics.ButtonHeight);
        ButtonSkin.CreateAndAttach(confirmButton, ButtonLookCatalog.Primary);
        StackPanel buttonsStackPanel = CreateStepButtons(confirmButton, HandleVerifyRequested);
        StackPanel codeStackPanel = CreateSection(
            hintLabel,
            qrCodePanel,
            manualKeyLabel,
            fieldStackPanel,
            timeLeftLabel,
            emailCodePanel,
            useAppPanel,
            buttonsStackPanel);
        return ViewFactory.CreateToggledContainer(codeStackPanel, nameof(TwoFactorSettingsViewModel.IsCodeStep));
    }

    private Panel CreateEmailCodeButton()
    {
        Button button = ViewFactory.CreateBoundButton(
            nameof(TwoFactorSettingsViewModel.EmailCodeButtonTextKey),
            DialogMetrics.ContentWidth,
            DialogMetrics.ButtonHeight);
        ButtonSkin.CreateAndAttach(button, ButtonLookCatalog.Secondary);
        button.SetBinding(nameof(IsEnabled), nameof(TwoFactorSettingsViewModel.IsIdle));
        button.Click += HandleEmailCodeClick;
        Panel buttonPanel = ViewFactory.CreateToggledContainer(button, nameof(TwoFactorSettingsViewModel.OffersEmailCode));
        return buttonPanel;
    }

    private async void HandleEmailCodeClick(object? sender, EventArgs e)
    {
        try
        {
            await _viewModel.SendEmailCode();
            FocusCurrentField();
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
            DialogMetrics.ContentWidth,
            DialogMetrics.ButtonHeight);
        ButtonSkin.CreateAndAttach(button, ButtonLookCatalog.Plain);
        button.SetBinding(nameof(IsEnabled), nameof(TwoFactorSettingsViewModel.IsIdle));
        button.Click += HandleUseAppClick;
        Panel buttonPanel = ViewFactory.CreateToggledContainer(
            button,
            nameof(TwoFactorSettingsViewModel.OffersAuthenticator));
        return buttonPanel;
    }

    private void HandleUseAppClick(object? sender, EventArgs e)
    {
        _viewModel.UseAuthenticator();
        FocusCurrentField();
    }

    private Panel CreateQrCode()
    {
        var qrCodePanel = new Panel
        {
            Width = DialogMetrics.ContentWidth,
            WidthUnits = DimensionUnitType.Absolute,
            HeightUnits = DimensionUnitType.RelativeToChildren,
        };
        qrCodePanel.Visual.Children.Add(_qrCodeSprite);
        qrCodePanel.SetBinding(nameof(IsVisible), nameof(TwoFactorSettingsViewModel.ShowsQrCode));
        return qrCodePanel;
    }

    private async void HandleVerifyRequested(object? sender, EventArgs e)
    {
        try
        {
            await _viewModel.ConfirmCode();
            FocusCurrentField();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The code could not be sent because the connection is closed.", ex);
        }
    }

    private static NoticeBox CreateNotice()
    {
        var noticeBox = new NoticeBox(DialogMetrics.ContentWidth);
        noticeBox.SetBinding(nameof(NoticeBox.Tone), nameof(TwoFactorSettingsViewModel.NoticeTone));
        noticeBox.SetBinding(nameof(NoticeBox.Message), nameof(TwoFactorSettingsViewModel.NoticeMessage));
        noticeBox.SetBinding(nameof(IsVisible), nameof(TwoFactorSettingsViewModel.HasStepNotice));
        return noticeBox;
    }

    private void HandleViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(TwoFactorSettingsViewModel.SetupUri))
        {
            return;
        }

        ReplaceQrCode(_viewModel.SetupUri);
    }

    private void ReplaceQrCode(string setupUri)
    {
        _qrCodeTexture?.Dispose();
        _qrCodeTexture = null;
        _qrCodeSprite.Texture = null;
        if (setupUri.Length == 0)
        {
            return;
        }

        Texture2D qrCodeTexture = QrCodeTextureFactory.Create(setupUri);
        _qrCodeTexture = qrCodeTexture;
        _qrCodeSprite.Texture = qrCodeTexture;
        _qrCodeSprite.Width = qrCodeTexture.Width;
        _qrCodeSprite.Height = qrCodeTexture.Height;
        _qrCodeSprite.X = (DialogMetrics.ContentWidth - qrCodeTexture.Width) / HalvingDivisor;
    }
}
