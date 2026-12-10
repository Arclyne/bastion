using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Client.Networking.Matchmaking;
using Bastion.Client.Networking.Rooms;
using Bastion.Client.Screens.MainMenu.Rooms;
using Bastion.Client.Screens.MainMenu.Rooms.Settings;
using Bastion.Domain.Matches;
using Gum.Mvvm;

namespace Bastion.Client.Screens.MainMenu;

public sealed class SearchChoiceSheetViewModel : ViewModel
{
    public SearchChoiceSheetViewModel()
    {
        IEnumerable<RoomModeOptionViewModel> modes = PrivateRoomModes.All.Select(
            mode => new RoomModeOptionViewModel(mode));
        Modes = [.. modes];
        IEnumerable<RoomClockOptionViewModel> clocks = MatchClockPolicy.ClockMinuteOptions.Select(
            minutes => new RoomClockOptionViewModel(minutes));
        Clocks = [.. clocks];
        ShowChoice(RankedModes.DefaultChoice);
    }

    public IReadOnlyList<RoomModeOptionViewModel> Modes { get; }

    public IReadOnlyList<RoomClockOptionViewModel> Clocks { get; }

    public bool IsOpen
    {
        get => Get<bool>();
        private set => Set(value);
    }

    private RankedGameMode Mode
    {
        get => Get<RankedGameMode>();
        set => Set(value);
    }

    private byte ClockMinutes
    {
        get => Get<byte>();
        set => Set(value);
    }

    public void Open(RankedSearchChoice choice)
    {
        ArgumentNullException.ThrowIfNull(choice);

        ShowChoice(choice);
        IsOpen = true;
    }

    public void SelectMode(PrivateRoomGameMode mode)
    {
        Mode = RankedModes.ToRankedMode(mode);
        foreach (RoomModeOptionViewModel option in Modes)
        {
            option.IsSelected = option.Mode == mode;
        }
    }

    public void SelectClock(byte minutes)
    {
        ClockMinutes = minutes;
        foreach (RoomClockOptionViewModel clock in Clocks)
        {
            clock.IsSelected = clock.Minutes == minutes;
        }
    }

    public RankedSearchChoice GetChoice()
    {
        return new RankedSearchChoice(Mode, ClockMinutes);
    }

    public void Close()
    {
        IsOpen = false;
    }

    private void ShowChoice(RankedSearchChoice choice)
    {
        PrivateRoomGameMode roomMode = RankedModes.ToRoomMode(choice.GameMode);
        SelectMode(roomMode);
        SelectClock(choice.ClockMinutes);
    }
}
