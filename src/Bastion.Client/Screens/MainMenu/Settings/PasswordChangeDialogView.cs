using System;
using Bastion.Client.Controls;
using Bastion.Client.Localization;
using Bastion.Client.Theme;
using Gum.Forms.Controls;
using Gum.Forms.Data;
using log4net;

namespace Bastion.Client.Screens.MainMenu.Settings;

public sealed class PasswordChangeDialogView : DialogCard
{
    private const float RuleSpacing = 4;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(PasswordChangeDialogView));
    private static readonly InverseBooleanConverter _inverseBooleanConverter = new InverseBooleanConverter();

    private readonly PasswordChangeViewModel _viewModel;

    public PasswordChangeDialogView(PasswordChangeViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        _viewModel = viewModel;
        BindingContext = viewModel;
        Anchor(Gum.Wireframe.Anchor.Center);
        Label titleLabel = ViewFactory.CreateLabel(nameof(Strings.PasswordChangeTitle), TextStyleCatalog.DialogTitle);
        StackPanel currentPasswordStackPanel = CreateCurrentPasswordField();
        StackPanel newPasswordStackPanel = CreateNewPasswordField();
        StackPanel rulesStackPanel = CreateRules();
        StackPanel confirmationStackPanel = CreateConfirmationField();
        Label sessionsLabel = ViewFactory.CreateLabel(
            nameof(Strings.PasswordChangeSessionsWarning),
            TextStyleCatalog.Hint,
            DialogMetrics.ContentWidth);
        NoticeBox noticeBox = CreateNotice();
        StackPanel buttonsStackPanel = CreateButtons();
        Content.AddChild(titleLabel);
        Content.AddChild(currentPasswordStackPanel);
        Content.AddChild(newPasswordStackPanel);
        Content.AddChild(rulesStackPanel);
        Content.AddChild(confirmationStackPanel);
        Content.AddChild(sessionsLabel);
        Content.AddChild(noticeBox);
        Content.AddChild(buttonsStackPanel);
    }

    private static StackPanel CreateCurrentPasswordField()
    {
        PasswordField passwordField = CreatePasswordField(
            nameof(PasswordChangeViewModel.CurrentPassword),
            nameof(PasswordChangeViewModel.IsCurrentPasswordMissing));
        Label missingLabel = ViewFactory.CreateToggledLabel(
            nameof(Strings.PasswordChangeCurrentRequired),
            nameof(PasswordChangeViewModel.IsCurrentPasswordMissing),
            TextStyleCatalog.FieldError);
        return CreateField(nameof(Strings.PasswordChangeCurrentLabel), passwordField, missingLabel);
    }

    private static PasswordField CreatePasswordField(string passwordProperty, string errorProperty)
    {
        var passwordField = new PasswordField
        {
            Placeholder = string.Empty,
            Width = DialogMetrics.ContentWidth,
            Height = ScreenMetrics.FieldHeight,
        };
        passwordField.SetBinding(nameof(PasswordField.Password), passwordProperty);
        passwordField.SetBinding(nameof(PasswordField.HasError), errorProperty);
        passwordField.SetBinding(nameof(IsEnabled), nameof(PasswordChangeViewModel.IsIdle));
        return passwordField;
    }

    private static StackPanel CreateField(string captionKey, FrameworkElement input, Label warningLabel)
    {
        Label captionLabel = ViewFactory.CreateLabel(captionKey, TextStyleCatalog.FieldLabel);
        var fieldStackPanel = new StackPanel
        {
            Spacing = ScreenMetrics.FieldSpacing,
        };
        fieldStackPanel.AddChild(captionLabel);
        fieldStackPanel.AddChild(input);
        fieldStackPanel.AddChild(warningLabel);
        return fieldStackPanel;
    }

    private static StackPanel CreateNewPasswordField()
    {
        PasswordField passwordField = CreatePasswordField(
            nameof(PasswordChangeViewModel.NewPassword),
            nameof(PasswordChangeViewModel.IsNewPasswordRejected));
        Label rejectedLabel = ViewFactory.CreateToggledLabel(
            nameof(Strings.PasswordChangeNewRejected),
            nameof(PasswordChangeViewModel.IsNewPasswordRejected),
            TextStyleCatalog.FieldError);
        return CreateField(nameof(Strings.PasswordChangeNewLabel), passwordField, rejectedLabel);
    }

    private static StackPanel CreateRules()
    {
        StackPanel lengthRuleStackPanel = CreateRule(
            nameof(Strings.RegistrationPasswordLengthRule),
            nameof(PasswordChangeViewModel.IsNewPasswordLongEnough));
        StackPanel varietyRuleStackPanel = CreateRule(
            nameof(Strings.RegistrationPasswordVarietyRule),
            nameof(PasswordChangeViewModel.IsNewPasswordVariedEnough));
        StackPanel nicknameRuleStackPanel = CreateRule(
            nameof(Strings.PasswordChangeNicknameRule),
            nameof(PasswordChangeViewModel.IsNewPasswordFreeOfNickname));
        var rulesStackPanel = new StackPanel
        {
            Spacing = RuleSpacing,
        };
        rulesStackPanel.AddChild(lengthRuleStackPanel);
        rulesStackPanel.AddChild(varietyRuleStackPanel);
        rulesStackPanel.AddChild(nicknameRuleStackPanel);
        return rulesStackPanel;
    }

    private static StackPanel CreateRule(string ruleKey, string isMetProperty)
    {
        Label metLabel = ViewFactory.CreateLabel(ruleKey, TextStyleCatalog.PasswordRuleMet, DialogMetrics.ContentWidth);
        metLabel.SetBinding(nameof(IsVisible), isMetProperty);
        Label pendingLabel = ViewFactory.CreateLabel(ruleKey, TextStyleCatalog.Hint, DialogMetrics.ContentWidth);
        var pendingBinding = new Binding(isMetProperty)
        {
            Mode = BindingMode.OneWay,
            Converter = _inverseBooleanConverter,
        };
        pendingLabel.SetBinding(nameof(IsVisible), pendingBinding);
        var ruleStackPanel = new StackPanel();
        ruleStackPanel.AddChild(metLabel);
        ruleStackPanel.AddChild(pendingLabel);
        return ruleStackPanel;
    }

    private static StackPanel CreateConfirmationField()
    {
        PasswordField passwordField = CreatePasswordField(
            nameof(PasswordChangeViewModel.NewPasswordConfirmation),
            nameof(PasswordChangeViewModel.IsConfirmationMismatched));
        Label mismatchLabel = ViewFactory.CreateToggledLabel(
            nameof(Strings.PasswordChangeConfirmationMismatch),
            nameof(PasswordChangeViewModel.IsConfirmationMismatched),
            TextStyleCatalog.FieldError);
        return CreateField(nameof(Strings.PasswordChangeConfirmationLabel), passwordField, mismatchLabel);
    }

    private static NoticeBox CreateNotice()
    {
        var noticeBox = new NoticeBox(DialogMetrics.ContentWidth);
        noticeBox.SetBinding(nameof(NoticeBox.Tone), nameof(PasswordChangeViewModel.NoticeTone));
        noticeBox.SetBinding(nameof(NoticeBox.Message), nameof(PasswordChangeViewModel.NoticeMessage));
        noticeBox.SetBinding(nameof(IsVisible), nameof(PasswordChangeViewModel.HasNotice));
        return noticeBox;
    }

    private StackPanel CreateButtons()
    {
        Button cancelButton = CreateDialogButton(nameof(Strings.CommonCancelButton), ButtonLookCatalog.Secondary);
        cancelButton.SetBinding(nameof(IsEnabled), nameof(PasswordChangeViewModel.IsIdle));
        cancelButton.Click += HandleCancelClick;

        Button saveButton = ViewFactory.CreateBoundButton(
            nameof(PasswordChangeViewModel.SaveButtonTextKey),
            DialogMetrics.ButtonWidth,
            DialogMetrics.ButtonHeight);
        ButtonSkin.CreateAndAttach(saveButton, ButtonLookCatalog.Primary);
        saveButton.SetBinding(nameof(IsEnabled), nameof(PasswordChangeViewModel.IsIdle));
        saveButton.Click += HandleSaveClick;

        var rowStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = DialogMetrics.ButtonSpacing,
        };
        rowStackPanel.AddChild(cancelButton);
        rowStackPanel.AddChild(saveButton);
        return rowStackPanel;
    }

    private void HandleCancelClick(object? sender, EventArgs e)
    {
        _viewModel.Cancel();
    }

    private async void HandleSaveClick(object? sender, EventArgs e)
    {
        try
        {
            await _viewModel.Save();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The new password could not be sent because the connection is closed.", ex);
        }
    }
}
