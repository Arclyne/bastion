using System;
using Bastion.Client.Networking.Matchmaking;
using Bastion.Client.Networking.Rooms;
using Bastion.Client.Screens.MainMenu;
using Bastion.Client.Tests.Fakes;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu;

public sealed class TestSearchChoiceSheetViewModel
{
    private const byte ThreeMinutes = 3;
    private const byte TenMinutes = 10;

    private static readonly DateTimeOffset _openedAt = new(2026, 12, 31, 18, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan _shortInstant = TimeSpan.FromMilliseconds(1);
    private static readonly RankedSearchChoice _quickChoice = new(RankedGameMode.Quick, ThreeMinutes);

    private readonly ManualTimeProvider _timeProvider = new(_openedAt);
    private readonly SearchChoiceSheetViewModel _sheet;

    public TestSearchChoiceSheetViewModel()
    {
        _sheet = new SearchChoiceSheetViewModel(_timeProvider);
        _sheet.Open(_quickChoice);
    }

    [Fact]
    public void SelectMode_RightAfterOpening_KeepsTheShownMode()
    {
        _sheet.SelectMode(PrivateRoomGameMode.FourPlayers);

        Assert.Equal(RankedGameMode.Quick, _sheet.GetChoice().GameMode);
    }

    [Fact]
    public void SelectMode_JustBeforeThePauseEnds_KeepsTheShownMode()
    {
        _timeProvider.Advance(SearchChoiceSheetViewModel.PauseBeforeAnswer - _shortInstant);

        _sheet.SelectMode(PrivateRoomGameMode.FourPlayers);

        Assert.Equal(RankedGameMode.Quick, _sheet.GetChoice().GameMode);
    }

    [Fact]
    public void SelectMode_PauseOver_ChangesTheMode()
    {
        _timeProvider.Advance(SearchChoiceSheetViewModel.PauseBeforeAnswer);

        _sheet.SelectMode(PrivateRoomGameMode.FourPlayers);

        Assert.Equal(RankedGameMode.FourPlayers, _sheet.GetChoice().GameMode);
    }

    [Fact]
    public void SelectClock_RightAfterOpening_KeepsTheShownClock()
    {
        _sheet.SelectClock(TenMinutes);

        Assert.Equal(ThreeMinutes, _sheet.GetChoice().ClockMinutes);
    }

    [Fact]
    public void Cancel_RightAfterOpening_KeepsTheSheetOpen()
    {
        _sheet.Cancel();

        Assert.True(_sheet.IsOpen);
    }

    [Fact]
    public void Cancel_PauseOver_ClosesTheSheet()
    {
        _timeProvider.Advance(SearchChoiceSheetViewModel.PauseBeforeAnswer);

        _sheet.Cancel();

        Assert.False(_sheet.IsOpen);
    }

    [Fact]
    public void Close_RightAfterOpening_ClosesTheSheet()
    {
        _sheet.Close();

        Assert.False(_sheet.IsOpen);
    }

    [Fact]
    public void Open_AfterAnEarlierSheet_WaitsAgain()
    {
        _timeProvider.Advance(SearchChoiceSheetViewModel.PauseBeforeAnswer);
        _sheet.Close();
        _sheet.Open(_quickChoice);

        _sheet.SelectMode(PrivateRoomGameMode.FourPlayers);

        Assert.Equal(RankedGameMode.Quick, _sheet.GetChoice().GameMode);
    }
}
