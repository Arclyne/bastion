using System;
using Bastion.Client.Theme;
using Gum.DataTypes;
using Gum.Forms;
using Gum.Forms.Controls;
using Gum.Wireframe;

namespace Bastion.Client.Screens.MainMenu.History;

public sealed class MatchHistoryRowView : Panel
{
    private const float RowWidth = PanelMetrics.ContentWidth - ScrollBarAllowance;
    private const float ScrollBarAllowance = 28;
    private const float RowHeight = 64;
    private const float EloColumnWidth = 72;
    private const float TextColumnWidth = RowWidth - EloColumnWidth - (PanelMetrics.RowContentPaddingX * PaddedSides);
    private const int PaddedSides = 3;

    private MatchHistoryRowView(MatchHistoryRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);

        Width = RowWidth;
        WidthUnits = DimensionUnitType.Absolute;
        Height = RowHeight;
        HeightUnits = DimensionUnitType.Absolute;
        StackPanel textStackPanel = CreateText(row);
        Label eloLabel = CreateElo(row);
        AddChild(textStackPanel);
        AddChild(eloLabel);
    }

    public static VisualTemplate CreateTemplate()
    {
        return new VisualTemplate(CreateVisual);
    }

    private static StackPanel CreateText(MatchHistoryRowViewModel row)
    {
        TextStyle resultStyle = PickResultStyle(row);
        Label resultLabel = ViewFactory.CreateUntranslatedLabel(row.ResultText, resultStyle);
        Label rivalsLabel = ViewFactory.CreateUntranslatedLabel(row.RivalsText, TextStyleCatalog.ChatAuthor);
        Label detailLabel = ViewFactory.CreateUntranslatedLabel(row.DetailText, TextStyleCatalog.Hint);
        var textStackPanel = new StackPanel
        {
            Spacing = PanelMetrics.TextSpacing,
        };
        ViewFactory.SetFixedWidth(textStackPanel, TextColumnWidth);
        textStackPanel.AddChild(resultLabel);
        textStackPanel.AddChild(rivalsLabel);
        textStackPanel.AddChild(detailLabel);
        textStackPanel.Anchor(Gum.Wireframe.Anchor.Left);
        textStackPanel.X = PanelMetrics.RowContentPaddingX;
        return textStackPanel;
    }

    private static TextStyle PickResultStyle(MatchHistoryRowViewModel row)
    {
        if (row.IsWon)
        {
            return TextStyleCatalog.EloGain;
        }

        if (row.IsLost)
        {
            return TextStyleCatalog.EloLoss;
        }

        return TextStyleCatalog.LeaderboardElo;
    }

    private static Label CreateElo(MatchHistoryRowViewModel row)
    {
        TextStyle eloStyle = PickEloStyle(row);
        Label eloLabel = ViewFactory.CreateUntranslatedLabel(row.EloText, eloStyle);
        eloLabel.Anchor(Gum.Wireframe.Anchor.Right);
        eloLabel.X = -PanelMetrics.RowContentPaddingX;
        return eloLabel;
    }

    private static TextStyle PickEloStyle(MatchHistoryRowViewModel row)
    {
        if (row.IsEloGained)
        {
            return TextStyleCatalog.EloGain;
        }

        if (row.IsEloLost)
        {
            return TextStyleCatalog.EloLoss;
        }

        return TextStyleCatalog.Hint;
    }

    private static GraphicalUiElement CreateVisual(object? item)
    {
        MatchHistoryRowViewModel row = ViewFactory.RequireRow<MatchHistoryRowViewModel>(item);
        var matchHistoryRowView = new MatchHistoryRowView(row);
        return matchHistoryRowView.Visual;
    }
}
