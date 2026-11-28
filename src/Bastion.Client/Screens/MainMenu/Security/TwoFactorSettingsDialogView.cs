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
    private readonly SpriteRuntime _qrCodeSprite;
    private Texture2D? _qrCodeTexture;

    public TwoFactorSettingsDialogView(TwoFactorSettingsViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        _viewModel = viewModel;
        BindingContext = viewModel;
        Anchor(Gum.Wireframe.Anchor.Center);
        _qrCodeSprite = new SpriteRuntime
        {
            WidthUnits = DimensionUnitType.Absolute,
            HeightUnits = DimensionUnitType.Absolute,
        };
        Label titleLabel = ViewFactory.CreateLabel(nameof(Strings.TwoFactorTitle), TextStyleCatalog.DialogTitle);
        Panel overviewPanel = CreateOverview();
        Panel passwordPanel = CreatePasswordStep();
        Panel codePanel = CreateCodeStep();
        NoticeBox noticeBox = CreateNotice();
        Button closeButton = CreateWideButton(nameof(Strings.TwoFactorCloseButton), HandleCloseClick);
        closeButton.SetBinding(nameof(IsEnabled), nameof(TwoFactorSettingsViewModel.IsIdle));
        Content.AddChild(titleLabel);
        Content.AddChild(overviewPanel);
        Content.AddChild(passwordPanel);
        Content.AddChild(codePanel);
        Content.AddChild(noticeBox);
        Content.AddChild(closeButton);
        _viewModel.PropertyChanged += HandleViewModelPropertyChanged;
    }

    private Panel CreateOverview()
    {
        Label statusLabel = ViewFactory.CreateBoundLabel(
            nameof(TwoFactorSettingsViewModel.StatusTextKey),
            TextStyleCatalog.DialogMessage,
            DialogMetrics.ContentWidth);
        Button changeButton = ViewFactory.CreateBoundButton(
            nameof(TwoFactorSettingsViewModel.ChangeButtonTextKey),
            DialogMetrics.ContentWidth,
            DialogMetrics.ButtonHeight);
        ButtonSkin.CreateAndAttach(changeButton, ButtonLookCatalog.Secondary);
        changeButton.SetBinding(nameof(IsEnabled), nameof(TwoFactorSettingsViewModel.IsIdle));
        changeButton.Click += HandleChangeClick;
        StackPanel overviewStackPanel = CreateSection(statusLabel, changeButton);
        return ViewFactory.CreateToggledContainer(overviewStackPanel, nameof(TwoFactorSettingsViewModel.IsOverviewStep));
    }

    private void HandleChangeClick(object? sender, EventArgs e)
    {
        _viewModel.BeginChange();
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
        var passwordField = new PasswordField
        {
            Placeholder = string.Empty,
            Width = DialogMetrics.ContentWidth,
            Height = ScreenMetrics.FieldHeight,
        };
        passwordField.SetBinding(nameof(PasswordField.Password), nameof(TwoFactorSettingsViewModel.Password));
        passwordField.SetBinding(nameof(PasswordField.HasError), nameof(TwoFactorSettingsViewModel.IsPasswordMissing));
        passwordField.SetBinding(nameof(IsEnabled), nameof(TwoFactorSettingsViewModel.IsIdle));
        Label warningLabel = ViewFactory.CreateToggledLabel(
            nameof(Strings.TwoFactorPasswordRequired),
            nameof(TwoFactorSettingsViewModel.IsPasswordMissing),
            TextStyleCatalog.FieldError);
        StackPanel fieldStackPanel = CreateField(nameof(Strings.TwoFactorPasswordLabel), passwordField, warningLabel);
        StackPanel buttonsStackPanel = CreateStepButtons(nameof(Strings.TwoFactorContinueButton), HandleContinueClick);
        StackPanel passwordStackPanel = CreateSection(fieldStackPanel, buttonsStackPanel);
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

    private StackPanel CreateStepButtons(string confirmTextKey, EventHandler handleConfirmClick)
    {
        Button cancelButton = CreateDialogButton(nameof(Strings.CommonCancelButton), ButtonLookCatalog.Secondary);
        cancelButton.SetBinding(nameof(IsEnabled), nameof(TwoFactorSettingsViewModel.IsIdle));
        cancelButton.Click += HandleCancelClick;

        Button confirmButton = CreateDialogButton(confirmTextKey, ButtonLookCatalog.Primary);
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

    private async void HandleContinueClick(object? sender, EventArgs e)
    {
        try
        {
            await _viewModel.ConfirmPassword();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The password could not be sent because the connection is closed.", ex);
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
        var codeTextField = new TextField
        {
            Placeholder = string.Empty,
            Width = DialogMetrics.ContentWidth,
            Height = ScreenMetrics.FieldHeight,
        };
        codeTextField.SetBinding(nameof(TextField.Text), nameof(TwoFactorSettingsViewModel.AuthenticatorCode));
        codeTextField.SetBinding(nameof(TextField.HasError), nameof(TwoFactorSettingsViewModel.HasCodeError));
        codeTextField.SetBinding(nameof(IsEnabled), nameof(TwoFactorSettingsViewModel.IsIdle));
        Label warningLabel = ViewFactory.CreateToggledLabel(
            nameof(Strings.TwoFactorCodeRequired),
            nameof(TwoFactorSettingsViewModel.IsCodeMissing),
            TextStyleCatalog.FieldError);
        Label malformedWarningLabel = ViewFactory.CreateToggledLabel(
            nameof(Strings.TwoFactorCodeMalformed),
            nameof(TwoFactorSettingsViewModel.IsCodeMalformed),
            TextStyleCatalog.FieldError);
        StackPanel fieldStackPanel = CreateField(
            nameof(Strings.TwoFactorCodeLabel),
            codeTextField,
            warningLabel,
            malformedWarningLabel);
        StackPanel buttonsStackPanel = CreateStepButtons(nameof(Strings.TwoFactorVerifyButton), HandleVerifyClick);
        StackPanel codeStackPanel = CreateSection(hintLabel, qrCodePanel, manualKeyLabel, fieldStackPanel, buttonsStackPanel);
        return ViewFactory.CreateToggledContainer(codeStackPanel, nameof(TwoFactorSettingsViewModel.IsCodeStep));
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

    private async void HandleVerifyClick(object? sender, EventArgs e)
    {
        try
        {
            await _viewModel.ConfirmCode();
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
        noticeBox.SetBinding(nameof(IsVisible), nameof(TwoFactorSettingsViewModel.HasNotice));
        return noticeBox;
    }

    private void HandleCloseClick(object? sender, EventArgs e)
    {
        _viewModel.Close();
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
