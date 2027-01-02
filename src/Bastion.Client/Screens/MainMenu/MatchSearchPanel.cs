using System;
using Bastion.Client.Controls;
using Bastion.Client.Localization;
using Bastion.Client.Theme;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using log4net;

namespace Bastion.Client.Screens.MainMenu;

public sealed class MatchSearchPanel : Panel
{
    private const float PanelWidth = 360;
    private const float ActionRowHeight = RowSpacing + CancelButtonHeight + PaddingY;
    private const float PanelRadius = 18;
    private const float PanelShadowOffsetY = 18;
    private const float PanelShadowBlur = 44;
    private const float PaddingX = 16;
    private const float PaddingY = 14;
    private const float RowSpacing = 12;
    private const float IconSize = 44;
    private const float IconRadius = 13;
    private const float SpinnerSize = 24;
    private const float TextX = IconSize + RowSpacing;
    private const float TextWidth = PanelWidth - (PaddingX * HorizontalSideCount) - TextX;
    private const float TextSpacing = 2;
    private const float ElapsedOffsetY = 2;
    private const float CancelButtonWidth = 100;
    private const float CancelButtonHeight = 36;
    private const int HorizontalSideCount = 2;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(MatchSearchPanel));

    private readonly MatchSearchViewModel _viewModel;

    public MatchSearchPanel(MatchSearchViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        _viewModel = viewModel;
        BindingContext = viewModel;
        Width = PanelWidth;
        WidthUnits = DimensionUnitType.Absolute;
        Height = ActionRowHeight;
        HeightUnits = DimensionUnitType.RelativeToChildren;
        SetBinding(nameof(IsVisible), nameof(MatchSearchViewModel.IsSearching));
        Panel statusRowPanel = CreateStatusRow(viewModel);
        Button cancelButton = CreateCancelButton();
        AddChild(statusRowPanel);
        AddChild(cancelButton);
        RectangleRuntime surface = ShapeFactory.CreateRaisedSurface(PanelRadius, PanelShadowOffsetY, PanelShadowBlur);
        ShapeFactory.InsertBehindContent(Visual, surface);
    }

    private static Panel CreateStatusRow(MatchSearchViewModel viewModel)
    {
        var statusRowPanel = new Panel
        {
            X = PaddingX,
            Y = PaddingY,
            Width = -(PaddingX * HorizontalSideCount),
            WidthUnits = DimensionUnitType.RelativeToParent,
            Height = 0,
            HeightUnits = DimensionUnitType.RelativeToChildren,
        };
        statusRowPanel.Visual.Children.Add(CreateIconBox());
        statusRowPanel.AddChild(CreateTextColumn(viewModel));
        statusRowPanel.AddChild(CreateElapsedLabel(viewModel));
        return statusRowPanel;
    }

    private static RectangleRuntime CreateIconBox()
    {
        RectangleRuntime iconBox = ShapeFactory.CreateRounded(Palette.RejoinSoft, IconRadius);
        iconBox.Anchor(Gum.Wireframe.Anchor.TopLeft);
        iconBox.Width = IconSize;
        iconBox.WidthUnits = DimensionUnitType.Absolute;
        iconBox.Height = IconSize;
        iconBox.HeightUnits = DimensionUnitType.Absolute;
        var spinner = new LoadingSpinner(SpinnerSize);
        ViewFactory.CenterHorizontally(spinner);
        ViewFactory.CenterVertically(spinner);
        iconBox.Children.Add(spinner.Visual);
        return iconBox;
    }

    private static StackPanel CreateTextColumn(MatchSearchViewModel viewModel)
    {
        Label titleLabel = ViewFactory.CreateLabel(
            nameof(Strings.MatchSearchSearchingTitle),
            TextStyleCatalog.SearchToastTitle);
        Label detailLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(MatchSearchViewModel.SearchDetail),
            TextStyleCatalog.SearchToastDetail,
            TextWidth);
        detailLabel.BindingContext = viewModel;
        var textColumnStackPanel = new StackPanel
        {
            X = TextX,
            Spacing = TextSpacing,
        };
        textColumnStackPanel.AddChild(titleLabel);
        textColumnStackPanel.AddChild(detailLabel);
        return textColumnStackPanel;
    }

    private static Label CreateElapsedLabel(MatchSearchViewModel viewModel)
    {
        Label elapsedLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(MatchSearchViewModel.ElapsedText),
            TextStyleCatalog.SearchToastElapsed);
        elapsedLabel.BindingContext = viewModel;
        elapsedLabel.Anchor(Gum.Wireframe.Anchor.TopRight);
        elapsedLabel.Y = ElapsedOffsetY;
        return elapsedLabel;
    }

    private Button CreateCancelButton()
    {
        Button cancelButton = ViewFactory.CreateButton(
            nameof(Strings.CommonCancelButton),
            CancelButtonWidth,
            CancelButtonHeight);
        ButtonSkin.CreateAndAttach(cancelButton, ButtonLookCatalog.Secondary);
        cancelButton.SetBinding(nameof(IsEnabled), nameof(MatchSearchViewModel.CanCancelSearch));
        cancelButton.Anchor(Gum.Wireframe.Anchor.BottomRight);
        cancelButton.X = -PaddingX;
        cancelButton.Y = -PaddingY;
        cancelButton.Click += HandleCancelClick;
        return cancelButton;
    }

    private async void HandleCancelClick(object? sender, EventArgs e)
    {
        try
        {
            await _viewModel.CancelSearch();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The match search could not be cancelled because the connection is closed.", ex);
        }
    }
}
