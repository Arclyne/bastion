using System;
using Bastion.Client.Screens.MainMenu.History;
using Bastion.Client.Screens.MainMenu.Profile;
using Bastion.Client.Tests.Fakes;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.History;

public sealed class TestRivalPickerViewModel
{
    private const string FirstRival = "pedro_peon";
    private const string SecondRival = "luis_quo";
    private const string ThirdRival = "ana_torres";
    private const string GuestRival = "Guest#7";
    private const int SecondOption = 1;
    private const int ThirdOption = 2;

    private readonly ManualTimeProvider _timeProvider = new(DateTimeOffset.UnixEpoch);
    private readonly RivalPickerViewModel _rivalPicker;
    private string _requestedNickname = string.Empty;

    public TestRivalPickerViewModel()
    {
        _rivalPicker = new RivalPickerViewModel(_timeProvider);
        _rivalPicker.ProfileRequested += RecordRequest;
    }

    [Fact]
    public void Pick_OneRival_RequestsTheirProfile()
    {
        _rivalPicker.Pick([FirstRival]);

        Assert.Equal(FirstRival, _requestedNickname);
    }

    [Fact]
    public void Pick_OneRival_DoesNotAsk()
    {
        _rivalPicker.Pick([FirstRival]);

        Assert.False(_rivalPicker.IsOpen);
    }

    [Fact]
    public void Pick_NoRivals_RequestsNothing()
    {
        _rivalPicker.Pick([]);

        Assert.Empty(_requestedNickname);
    }

    [Fact]
    public void Pick_NoRivals_DoesNotAsk()
    {
        _rivalPicker.Pick([]);

        Assert.False(_rivalPicker.IsOpen);
    }

    [Fact]
    public void Pick_ThreeRivals_ShowsTheThirdOption()
    {
        _rivalPicker.Pick([FirstRival, SecondRival, ThirdRival]);

        Assert.True(_rivalPicker.Options[ThirdOption].IsShown);
    }

    [Fact]
    public void Pick_ThreeRivals_AsksWhich()
    {
        _rivalPicker.Pick([FirstRival, SecondRival, ThirdRival]);

        Assert.True(_rivalPicker.IsOpen);
    }

    [Fact]
    public void Pick_ThreeRivals_RequestsNothingYet()
    {
        _rivalPicker.Pick([FirstRival, SecondRival, ThirdRival]);

        Assert.Empty(_requestedNickname);
    }

    [Fact]
    public void Pick_FewerRivalsThanBefore_HidesTheOption()
    {
        _rivalPicker.Pick([FirstRival, SecondRival, ThirdRival]);

        _rivalPicker.Pick([FirstRival, SecondRival]);

        Assert.False(_rivalPicker.Options[ThirdOption].IsShown);
    }

    [Fact]
    public void Choose_SecondOption_RequestsThatProfile()
    {
        _rivalPicker.Pick([FirstRival, SecondRival, ThirdRival]);
        _timeProvider.Advance(RivalPickerViewModel.PauseBeforeAnswer);

        _rivalPicker.Choose(_rivalPicker.Options[SecondOption]);

        Assert.Equal(SecondRival, _requestedNickname);
    }

    [Fact]
    public void Choose_AnyOption_ClosesTheDialog()
    {
        _rivalPicker.Pick([FirstRival, SecondRival, ThirdRival]);
        _timeProvider.Advance(RivalPickerViewModel.PauseBeforeAnswer);

        _rivalPicker.Choose(_rivalPicker.Options[SecondOption]);

        Assert.False(_rivalPicker.IsOpen);
    }

    [Fact]
    public void Choose_Guest_RequestsTheirStoredNickname()
    {
        _rivalPicker.Pick([FirstRival, GuestRival]);
        _timeProvider.Advance(RivalPickerViewModel.PauseBeforeAnswer);

        _rivalPicker.Choose(_rivalPicker.Options[SecondOption]);

        Assert.Equal(GuestRival, _requestedNickname);
    }

    [Fact]
    public void Choose_RightAfterAsking_RequestsNothing()
    {
        _rivalPicker.Pick([FirstRival, SecondRival, ThirdRival]);

        _rivalPicker.Choose(_rivalPicker.Options[SecondOption]);

        Assert.Empty(_requestedNickname);
    }

    [Fact]
    public void Cancel_RightAfterAsking_KeepsAsking()
    {
        _rivalPicker.Pick([FirstRival, SecondRival, ThirdRival]);

        _rivalPicker.Cancel();

        Assert.True(_rivalPicker.IsOpen);
    }

    [Fact]
    public void Cancel_PauseIsOver_ClosesTheDialog()
    {
        _rivalPicker.Pick([FirstRival, SecondRival, ThirdRival]);
        _timeProvider.Advance(RivalPickerViewModel.PauseBeforeAnswer);

        _rivalPicker.Cancel();

        Assert.False(_rivalPicker.IsOpen);
    }

    private void RecordRequest(object? sender, ProfileRequestedEventArgs e)
    {
        _requestedNickname = e.Nickname;
    }
}
