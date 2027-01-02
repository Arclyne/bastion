using System;
using Bastion.Client.Localization;
using Bastion.Client.Screens.MainMenu.Rooms.Settings;
using Bastion.Client.Theme;
using Gum.Forms.Controls;
using log4net;

namespace Bastion.Client.Screens.MainMenu;

public sealed class SearchChoiceSheetView : DialogCard
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(SearchChoiceSheetView));

    private readonly MatchSearchViewModel _matchSearch;
    private readonly SearchChoiceSheetViewModel _sheet;

    public SearchChoiceSheetView(MatchSearchViewModel matchSearch)
    {
        ArgumentNullException.ThrowIfNull(matchSearch);

        _matchSearch = matchSearch;
        _sheet = matchSearch.Sheet;
        BindingContext = matchSearch.Sheet;
        Anchor(Gum.Wireframe.Anchor.Center);
        Content.AddChild(ViewFactory.CreateLabel(nameof(Strings.MatchSearchChoiceTitle), TextStyleCatalog.DialogTitle));
        Content.AddChild(ViewFactory.CreateLabel(nameof(Strings.RoomModeLabel), TextStyleCatalog.FieldLabel));
        Content.AddChild(CreateModes());
        Content.AddChild(ViewFactory.CreateLabel(nameof(Strings.RoomClockLabel), TextStyleCatalog.FieldLabel));
        Content.AddChild(CreateClocks());
        Content.AddChild(CreateButtons());
    }

    private StackPanel CreateModes()
    {
        StackPanel rowStackPanel = OptionCardFactory.CreateRow();
        foreach (RoomModeOptionViewModel option in _sheet.Modes)
        {
            Button modeCard = OptionCardFactory.CreateModeCard(option, () => _sheet.SelectMode(option.Mode));
            rowStackPanel.AddChild(modeCard);
        }

        return rowStackPanel;
    }

    private StackPanel CreateClocks()
    {
        StackPanel rowStackPanel = OptionCardFactory.CreateRow();
        foreach (RoomClockOptionViewModel clock in _sheet.Clocks)
        {
            Button clockButton = OptionCardFactory.CreateClockButton(clock, () => _sheet.SelectClock(clock.Minutes));
            rowStackPanel.AddChild(clockButton);
        }

        return rowStackPanel;
    }

    private StackPanel CreateButtons()
    {
        Button cancelButton = CreateDialogButton(nameof(Strings.CommonCancelButton), ButtonLookCatalog.Secondary);
        cancelButton.Click += HandleCancelClick;
        Button searchButton = CreateDialogButton(nameof(Strings.MatchSearchConfirm), ButtonLookCatalog.Primary);
        searchButton.Click += HandleSearchClick;
        var rowStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = DialogMetrics.ButtonSpacing,
        };
        rowStackPanel.AddChild(cancelButton);
        rowStackPanel.AddChild(searchButton);
        return rowStackPanel;
    }

    private void HandleCancelClick(object? sender, EventArgs e)
    {
        _sheet.Cancel();
    }

    private async void HandleSearchClick(object? sender, EventArgs e)
    {
        try
        {
            await _matchSearch.ConfirmChoice();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The match search could not be started because the connection is closed.", ex);
        }
    }
}
