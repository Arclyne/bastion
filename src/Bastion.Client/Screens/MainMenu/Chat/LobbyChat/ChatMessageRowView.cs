using System;
using Bastion.Client.Localization;
using Bastion.Client.Screens.Reports;
using Bastion.Client.Theme;
using Gum.DataTypes;
using Gum.Forms;
using Gum.Forms.Controls;
using Gum.Wireframe;

namespace Bastion.Client.Screens.MainMenu.Chat.LobbyChat;

public sealed class ChatMessageRowView : StackPanel
{
    private const float HeaderSpacing = 8;
    private const float ReportButtonWidth = 90;
    private const float ReportButtonHeight = 26;
    private const float ReportableAuthorWidth = 180;

    private ChatMessageRowView(ChatMessageRowViewModel row, float rowWidth, ReportDialogViewModel? reportDialog)
    {
        ArgumentNullException.ThrowIfNull(row);

        BindingContext = row;
        Width = rowWidth;
        WidthUnits = DimensionUnitType.Absolute;
        Spacing = PanelMetrics.TextSpacing;
        ReportDialogViewModel? authorReport = reportDialog is { CanReport: true } && !row.IsOwn ? reportDialog : null;
        StackPanel headerStackPanel = CreateHeader(row, authorReport);
        Label textLabel = CreateFixedLabel(row.Text, TextStyleCatalog.NoticeMessage, rowWidth);
        Label pendingStateLabel = CreateStateLabel(
            nameof(ChatMessageRowViewModel.IsPending),
            TextStyleCatalog.Hint,
            rowWidth);
        Label failedStateLabel = CreateStateLabel(
            nameof(ChatMessageRowViewModel.HasFailed),
            TextStyleCatalog.FieldError,
            rowWidth);
        AddChild(headerStackPanel);
        AddChild(textLabel);
        AddChild(pendingStateLabel);
        AddChild(failedStateLabel);
    }

    public static VisualTemplate CreateTemplate(float rowWidth)
    {
        return new VisualTemplate(item => CreateVisual(item, rowWidth, reportDialog: null));
    }

    public static VisualTemplate CreateReportableTemplate(float rowWidth, ReportDialogViewModel reportDialog)
    {
        ArgumentNullException.ThrowIfNull(reportDialog);

        return new VisualTemplate(item => CreateVisual(item, rowWidth, reportDialog));
    }

    private static StackPanel CreateHeader(ChatMessageRowViewModel row, ReportDialogViewModel? authorReport)
    {
        TextStyle authorStyle = row.IsOwn ? TextStyleCatalog.ChatOwnAuthor : TextStyleCatalog.ChatAuthor;
        Label timeLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(ChatMessageRowViewModel.TimeText),
            TextStyleCatalog.Hint);
        Label authorLabel = ViewFactory.CreateUntranslatedLabel(row.AuthorText, authorStyle);
        if (authorReport is not null)
        {
            ViewFactory.SetFixedWidth(authorLabel, ReportableAuthorWidth);
        }

        var headerStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = HeaderSpacing,
        };
        headerStackPanel.AddChild(authorLabel);
        headerStackPanel.AddChild(timeLabel);
        if (authorReport is not null)
        {
            Button reportButton = CreateReportButton(row.AuthorNickname, authorReport);
            headerStackPanel.AddChild(reportButton);
        }

        return headerStackPanel;
    }

    private static Button CreateReportButton(string nickname, ReportDialogViewModel reportDialog)
    {
        Button reportButton = ViewFactory.CreateButton(
            nameof(Strings.ReportPlayer),
            ReportButtonWidth,
            ReportButtonHeight);
        ButtonSkin.CreateAndAttach(reportButton, ButtonLookCatalog.Pill);
        reportButton.Click += (_, _) => reportDialog.OpenFromLobbyChat(nickname);
        return reportButton;
    }

    private static Label CreateFixedLabel(string text, TextStyle style, float width)
    {
        Label label = ViewFactory.CreateUntranslatedLabel(text, style);
        ViewFactory.SetFixedWidth(label, width);
        return label;
    }

    private static Label CreateStateLabel(string visibilityProperty, TextStyle style, float width)
    {
        Label label = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(ChatMessageRowViewModel.StateText),
            style,
            width);
        label.SetBinding(nameof(IsVisible), visibilityProperty);
        return label;
    }

    private static GraphicalUiElement CreateVisual(
        object? item,
        float rowWidth,
        ReportDialogViewModel? reportDialog)
    {
        ChatMessageRowViewModel row = ViewFactory.RequireRow<ChatMessageRowViewModel>(item);
        var chatMessageRowView = new ChatMessageRowView(row, rowWidth, reportDialog);
        return chatMessageRowView.Visual;
    }
}
