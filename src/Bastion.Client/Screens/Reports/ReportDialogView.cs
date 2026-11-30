using System;
using Bastion.Client.Controls;
using Bastion.Client.Localization;
using Bastion.Client.Theme;
using Gum.DataTypes;
using Gum.Forms;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using log4net;

namespace Bastion.Client.Screens.Reports;

public sealed class ReportDialogView : DialogCard
{
    private const float FormSpacing = 8;
    private const float ReasonHeight = 50;
    private const float ReasonRadius = 12;
    private const float ReasonBorderWidth = 2;
    private const float ReasonPaddingX = 14;
    private const float ReasonTextSpacing = 1;
    private const float DescriptionHeight = 92;
    private const float EvidencePadding = 12;
    private const float EvidenceRadius = 12;
    private const float EvidenceSpacing = 3;
    private const int SideCount = 2;
    private const float EvidenceTextWidth = DialogMetrics.ContentWidth - (EvidencePadding * SideCount);

    private static readonly ILog _logger = LogManager.GetLogger(typeof(ReportDialogView));

    private readonly ReportDialogViewModel _dialog;

    public ReportDialogView(ReportDialogViewModel dialog)
    {
        ArgumentNullException.ThrowIfNull(dialog);

        _dialog = dialog;
        BindingContext = dialog;
        Anchor(Gum.Wireframe.Anchor.Center);
        StackPanel formStackPanel = CreateForm();
        StackPanel answerStackPanel = CreateAnswer();
        Content.AddChild(formStackPanel);
        Content.AddChild(answerStackPanel);
    }

    private static Label CreateBoundText(string textProperty, TextStyle style)
    {
        return ViewFactory.CreateBoundUntranslatedLabel(textProperty, style, DialogMetrics.ContentWidth);
    }

    private static Label CreateBoundError(string textProperty, string visibilityProperty)
    {
        Label errorLabel = CreateBoundText(textProperty, TextStyleCatalog.FieldError);
        errorLabel.SetBinding(nameof(IsVisible), visibilityProperty);
        return errorLabel;
    }

    private static TextField CreateDescriptionField()
    {
        var descriptionTextField = new TextField
        {
            Placeholder = nameof(Strings.ReportDescriptionPlaceholder),
            Width = DialogMetrics.ContentWidth,
            Height = DescriptionHeight,
            TextWrapping = TextWrapping.Wrap,
        };
        descriptionTextField.SetBinding(nameof(TextField.Text), nameof(ReportDialogViewModel.DescriptionText));
        descriptionTextField.SetBinding(nameof(TextField.HasError), nameof(ReportDialogViewModel.IsDescriptionTooLong));
        return descriptionTextField;
    }

    private static Panel CreateEvidence()
    {
        var evidencePanel = new Panel
        {
            Width = DialogMetrics.ContentWidth,
            WidthUnits = DimensionUnitType.Absolute,
            Height = EvidencePadding * SideCount,
            HeightUnits = DimensionUnitType.RelativeToChildren,
        };
        RectangleRuntime background = ShapeFactory.CreateRounded(Palette.InfoSoft, EvidenceRadius);
        ShapeFactory.InsertBehindContent(evidencePanel.Visual, background);
        Label headingLabel = ViewFactory.CreateLabel(nameof(Strings.ReportEvidenceHeading), TextStyleCatalog.NoticeTitle);
        Label evidenceLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(ReportDialogViewModel.EvidenceText),
            TextStyleCatalog.NoticeMessage,
            EvidenceTextWidth);
        var textStackPanel = new StackPanel
        {
            X = EvidencePadding,
            Y = EvidencePadding,
            Spacing = EvidenceSpacing,
        };
        textStackPanel.AddChild(headingLabel);
        textStackPanel.AddChild(evidenceLabel);
        evidencePanel.AddChild(textStackPanel);
        return evidencePanel;
    }

    private StackPanel CreateForm()
    {
        Label titleLabel = CreateBoundText(nameof(ReportDialogViewModel.TitleText), TextStyleCatalog.DialogTitle);
        Label originLabel = CreateBoundText(nameof(ReportDialogViewModel.OriginText), TextStyleCatalog.Hint);
        Label reasonHeadingLabel = ViewFactory.CreateLabel(
            nameof(Strings.ReportReasonHeading),
            TextStyleCatalog.FieldLabel);
        Label reasonErrorLabel = CreateBoundError(
            nameof(ReportDialogViewModel.ReasonErrorText),
            nameof(ReportDialogViewModel.HasReasonError));
        Label descriptionHeadingLabel = ViewFactory.CreateLabel(
            nameof(Strings.ReportDescriptionHeading),
            TextStyleCatalog.FieldLabel);
        Label counterLabel = CreateBoundText(nameof(ReportDialogViewModel.CounterText), TextStyleCatalog.Hint);
        Label descriptionErrorLabel = CreateBoundError(
            nameof(ReportDialogViewModel.DescriptionErrorText),
            nameof(ReportDialogViewModel.IsDescriptionTooLong));
        Label privacyLabel = ViewFactory.CreateLabel(nameof(Strings.ReportPrivacyNote), TextStyleCatalog.Hint);
        ViewFactory.SetFixedWidth(privacyLabel, DialogMetrics.ContentWidth);
        var formStackPanel = new StackPanel
        {
            Spacing = FormSpacing,
        };
        formStackPanel.SetBinding(nameof(IsVisible), nameof(ReportDialogViewModel.IsFormShown));
        formStackPanel.AddChild(titleLabel);
        formStackPanel.AddChild(originLabel);
        formStackPanel.AddChild(reasonHeadingLabel);
        foreach (ReportReasonOptionViewModel reason in _dialog.Reasons)
        {
            formStackPanel.AddChild(CreateReasonButton(reason));
        }

        formStackPanel.AddChild(reasonErrorLabel);
        formStackPanel.AddChild(descriptionHeadingLabel);
        formStackPanel.AddChild(CreateDescriptionField());
        formStackPanel.AddChild(counterLabel);
        formStackPanel.AddChild(descriptionErrorLabel);
        formStackPanel.AddChild(CreateEvidence());
        formStackPanel.AddChild(privacyLabel);
        formStackPanel.AddChild(CreateFormButtons());
        return formStackPanel;
    }

    private Button CreateReasonButton(ReportReasonOptionViewModel reason)
    {
        Button reasonButton = ViewFactory.CreateButton(string.Empty, DialogMetrics.ContentWidth, ReasonHeight);
        ButtonSkin.CreateAndAttach(reasonButton, ButtonLookCatalog.Secondary);
        reasonButton.BindingContext = reason;
        reasonButton.Visual.ExposeChildrenEvents = false;
        var selectedPanel = new Panel();
        selectedPanel.Dock(Gum.Wireframe.Dock.Fill);
        selectedPanel.SetBinding(nameof(IsVisible), nameof(ReportReasonOptionViewModel.IsSelected));
        RectangleRuntime fill = ShapeFactory.CreateRounded(Palette.Selected, ReasonRadius);
        fill.StrokeColor = Palette.Accent;
        fill.StrokeWidth = ReasonBorderWidth;
        ShapeFactory.InsertBehindContent(selectedPanel.Visual, fill);
        Label titleLabel = ViewFactory.CreateUntranslatedLabel(reason.TitleText, TextStyleCatalog.NoticeTitle);
        Label hintLabel = ViewFactory.CreateUntranslatedLabel(reason.HintText, TextStyleCatalog.Hint);
        var textStackPanel = new StackPanel
        {
            X = ReasonPaddingX,
            Spacing = ReasonTextSpacing,
        };
        textStackPanel.AddChild(titleLabel);
        textStackPanel.AddChild(hintLabel);
        ViewFactory.CenterVertically(textStackPanel);
        reasonButton.AddChild(selectedPanel);
        reasonButton.AddChild(textStackPanel);
        reasonButton.Click += (_, _) => _dialog.SelectReason(reason.Conduct);
        return reasonButton;
    }

    private StackPanel CreateFormButtons()
    {
        Button cancelButton = CreateDialogButton(nameof(Strings.ReportCancel), ButtonLookCatalog.Secondary);
        cancelButton.SetBinding(nameof(IsEnabled), nameof(ReportDialogViewModel.CanSend));
        cancelButton.Click += HandleCancelClick;
        Button sendButton = ViewFactory.CreateBoundButton(
            nameof(ReportDialogViewModel.SendKey),
            DialogMetrics.ButtonWidth,
            DialogMetrics.ButtonHeight);
        ButtonSkin.CreateAndAttach(sendButton, ButtonLookCatalog.Primary);
        sendButton.SetBinding(nameof(IsEnabled), nameof(ReportDialogViewModel.CanSend));
        sendButton.Click += HandleSendClick;
        var rowStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = DialogMetrics.ButtonSpacing,
        };
        rowStackPanel.AddChild(cancelButton);
        rowStackPanel.AddChild(sendButton);
        return rowStackPanel;
    }

    private StackPanel CreateAnswer()
    {
        Label titleLabel = CreateBoundText(nameof(ReportDialogViewModel.AnswerTitleText), TextStyleCatalog.DialogTitle);
        Label messageLabel = CreateBoundText(
            nameof(ReportDialogViewModel.AnswerMessageText),
            TextStyleCatalog.DialogMessage);
        Button answerButton = ViewFactory.CreateBoundButton(
            nameof(ReportDialogViewModel.AnswerButtonKey),
            DialogMetrics.ContentWidth,
            DialogMetrics.ButtonHeight);
        ButtonSkin.CreateAndAttach(answerButton, ButtonLookCatalog.Primary);
        answerButton.Click += HandleAnswerClick;
        var answerStackPanel = new StackPanel
        {
            Spacing = DialogMetrics.SectionSpacing,
        };
        answerStackPanel.SetBinding(nameof(IsVisible), nameof(ReportDialogViewModel.IsAnswerShown));
        answerStackPanel.AddChild(titleLabel);
        answerStackPanel.AddChild(messageLabel);
        answerStackPanel.AddChild(answerButton);
        return answerStackPanel;
    }

    private void HandleCancelClick(object? sender, EventArgs e)
    {
        _dialog.Close();
    }

    private void HandleAnswerClick(object? sender, EventArgs e)
    {
        _dialog.AcknowledgeAnswer();
    }

    private async void HandleSendClick(object? sender, EventArgs e)
    {
        try
        {
            await _dialog.Send();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The report could not be sent because the connection is closed.", ex);
        }
    }
}
