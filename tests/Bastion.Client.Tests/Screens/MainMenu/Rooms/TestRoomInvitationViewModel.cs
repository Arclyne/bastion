using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Rooms;
using Bastion.Client.Screens.MainMenu.Rooms.Invitations;
using Bastion.Client.Tests.Fakes;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Rooms;

public sealed class TestRoomInvitationViewModel : IDisposable
{
    private const string SessionToken = "session-token";
    private const string PreferredLanguage = "es-MX";
    private const string OtherHostNickname = "luis_quo";
    private const int InvitationSeconds = 60;
    private const int TenSeconds = 10;

    private static readonly DateTimeOffset _now = new(2026, 11, 19, 18, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan _invitationTime = TimeSpan.FromSeconds(InvitationSeconds);
    private static readonly TimeSpan _tenSeconds = TimeSpan.FromSeconds(TenSeconds);
    private static readonly TimeSpan _goneNoticeTime = TimeSpan.FromSeconds(RoomInvitationViewModel.GoneNoticeSeconds);

    private readonly FakeRoomInvitationClient _invitationClient = new();
    private readonly ManualTimeProvider _timeProvider = new(_now);
    private readonly List<string> _shownTitles = [];
    private readonly RoomInvitationViewModel _invitation;

    public TestRoomInvitationViewModel()
    {
        var session = new LoggedInSession(SessionToken, PrivateRoomSampleFactory.GuestNickname, PreferredLanguage);
        Func<RoomInvitationViewModel> createViewModel =
            () => new RoomInvitationViewModel(session, _invitationClient, _timeProvider);
        _invitation = InlineUiContext.CreateViewModel(createViewModel);
    }

    public void Dispose()
    {
        _invitation.Dispose();
    }

    [Fact]
    public void InvitationStarted_FromHost_ShowsTheToast()
    {
        InviteByHost(PrivateRoomSampleFactory.HostNickname);

        Assert.True(_invitation.IsToastVisible);
    }

    [Fact]
    public void InvitationStarted_FromHost_NamesTheHost()
    {
        InviteByHost(PrivateRoomSampleFactory.HostNickname);

        Assert.Contains(PrivateRoomSampleFactory.HostNickname, _invitation.TitleText, StringComparison.Ordinal);
    }

    [Fact]
    public void InvitationStarted_TenSecondsLater_CountsDown()
    {
        InviteByHost(PrivateRoomSampleFactory.HostNickname);
        string expectedSeconds = (InvitationSeconds - TenSeconds).ToString(CultureInfo.CurrentCulture);

        _timeProvider.Advance(_tenSeconds);

        Assert.Contains(expectedSeconds, _invitation.DetailText, StringComparison.Ordinal);
    }

    [Fact]
    public void InvitationStarted_AfterItsLifetime_ShowsItIsGone()
    {
        InviteByHost(PrivateRoomSampleFactory.HostNickname);

        _timeProvider.Advance(_invitationTime);

        Assert.True(_invitation.IsGone);
    }

    [Fact]
    public void InvitationStarted_GoneNoticeShown_HidesTheToastAfterAWhile()
    {
        InviteByHost(PrivateRoomSampleFactory.HostNickname);
        _timeProvider.Advance(_invitationTime);

        _timeProvider.Advance(_goneNoticeTime);

        Assert.False(_invitation.IsToastVisible);
    }

    [Fact]
    public void InvitationEnded_ShownInvitationWithdrawn_ShowsItIsGone()
    {
        InviteByHost(PrivateRoomSampleFactory.HostNickname);

        _invitationClient.RaiseInvitationEnded(
            PrivateRoomSampleFactory.HostNickname,
            PrivateRoomSampleFactory.GuestNickname,
            InvitationEndReason.Withdrawn);

        Assert.Equal(Strings.RoomChallengeNoLongerValid, _invitation.TitleText);
    }

    [Fact]
    public void InvitationEnded_AcceptedOnOtherDevice_ShowsItIsGone()
    {
        InviteByHost(PrivateRoomSampleFactory.HostNickname);

        _invitationClient.RaiseInvitationEnded(
            PrivateRoomSampleFactory.HostNickname,
            PrivateRoomSampleFactory.GuestNickname,
            InvitationEndReason.Accepted);

        Assert.True(_invitation.IsGone);
    }

    [Fact]
    public async Task Decline_EndArrivesDuringTheAnswer_HidesTheToast()
    {
        InviteByHost(PrivateRoomSampleFactory.HostNickname);
        _invitationClient.InviteeEndedDuringAnswer = PrivateRoomSampleFactory.GuestNickname;
        _timeProvider.Advance(RoomInvitationViewModel.PauseBeforeAnswer);

        await _invitation.Decline();

        Assert.False(_invitation.IsToastVisible);
    }

    [Fact]
    public async Task Accept_EndArrivesDuringTheAnswer_NeverSaysItIsGone()
    {
        InviteByHost(PrivateRoomSampleFactory.HostNickname);
        _invitationClient.InviteeEndedDuringAnswer = PrivateRoomSampleFactory.GuestNickname;
        _invitationClient.NextRoom = PrivateRoomSampleFactory.CreateWithGuest(isGuestReady: false);
        _invitation.PropertyChanged += RecordTitle;
        _timeProvider.Advance(RoomInvitationViewModel.PauseBeforeAnswer);

        await _invitation.Accept();

        Assert.DoesNotContain(Strings.RoomChallengeNoLongerValid, _shownTitles);
    }

    [Fact]
    public void InvitationEnded_InvitationToSomeoneElse_KeepsTheToast()
    {
        InviteByHost(PrivateRoomSampleFactory.HostNickname);

        _invitationClient.RaiseInvitationEnded(
            PrivateRoomSampleFactory.HostNickname,
            OtherHostNickname,
            InvitationEndReason.Expired);

        Assert.False(_invitation.IsGone);
    }

    [Fact]
    public async Task Accept_ShownInvitation_AcceptsTheHostsInvitation()
    {
        InviteByHost(PrivateRoomSampleFactory.HostNickname);
        _invitationClient.NextRoom = PrivateRoomSampleFactory.CreateWithGuest(isGuestReady: false);
        _timeProvider.Advance(RoomInvitationViewModel.PauseBeforeAnswer);

        await _invitation.Accept();

        Assert.Equal(PrivateRoomSampleFactory.HostNickname, Assert.Single(_invitationClient.AcceptedHostNicknames));
    }

    [Fact]
    public async Task Accept_ShownInvitation_HidesTheToast()
    {
        InviteByHost(PrivateRoomSampleFactory.HostNickname);
        _invitationClient.NextRoom = PrivateRoomSampleFactory.CreateWithGuest(isGuestReady: false);
        _timeProvider.Advance(RoomInvitationViewModel.PauseBeforeAnswer);

        await _invitation.Accept();

        Assert.False(_invitation.IsToastVisible);
    }

    [Fact]
    public async Task Accept_InvitationNoLongerValid_ShowsItIsGone()
    {
        InviteByHost(PrivateRoomSampleFactory.HostNickname);
        _invitationClient.Failure = new InvitationRejectedException(
            InvitationRejection.NoLongerValid,
            TimeSpan.Zero,
            new InvalidOperationException());
        _timeProvider.Advance(RoomInvitationViewModel.PauseBeforeAnswer);

        await _invitation.Accept();

        Assert.True(_invitation.IsGone);
    }

    [Fact]
    public async Task Accept_ServerUnreachable_ShowsTheFailure()
    {
        InviteByHost(PrivateRoomSampleFactory.HostNickname);
        _invitationClient.Failure = new ServerUnreachableException(new InvalidOperationException());
        _timeProvider.Advance(RoomInvitationViewModel.PauseBeforeAnswer);

        await _invitation.Accept();

        Assert.Equal(Strings.RoomInvitationFailed, _invitation.ErrorText);
    }

    [Fact]
    public async Task Decline_TwoInvitations_ShowsTheNextHost()
    {
        InviteByHost(PrivateRoomSampleFactory.HostNickname);
        InviteByHost(OtherHostNickname);
        _timeProvider.Advance(RoomInvitationViewModel.PauseBeforeAnswer);

        await _invitation.Decline();

        Assert.Contains(OtherHostNickname, _invitation.TitleText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Decline_OnlyInvitation_HidesTheToast()
    {
        InviteByHost(PrivateRoomSampleFactory.HostNickname);
        _timeProvider.Advance(RoomInvitationViewModel.PauseBeforeAnswer);

        await _invitation.Decline();

        Assert.False(_invitation.IsToastVisible);
    }

    [Fact]
    public void Dispose_ToastShown_StopsTheCountdown()
    {
        InviteByHost(PrivateRoomSampleFactory.HostNickname);

        _invitation.Dispose();

        Assert.Equal(0, _timeProvider.CountActiveTimers());
    }

    [Fact]
    public async Task Accept_RightAfterTheChallengeAppears_SendsNothing()
    {
        InviteByHost(PrivateRoomSampleFactory.HostNickname);

        await _invitation.Accept();

        Assert.Empty(_invitationClient.AcceptedHostNicknames);
    }

    [Fact]
    public async Task Decline_DoubleClickWithAnotherChallenge_KeepsTheNextOne()
    {
        InviteByHost(PrivateRoomSampleFactory.HostNickname);
        InviteByHost(OtherHostNickname);
        _timeProvider.Advance(RoomInvitationViewModel.PauseBeforeAnswer);
        await _invitation.Decline();

        await _invitation.Decline();

        Assert.Contains(OtherHostNickname, _invitation.TitleText, StringComparison.Ordinal);
    }

    private void InviteByHost(string hostNickname)
    {
        PrivateRoomOptions options = PrivateRoomSampleFactory.ClassicOptions;
        _invitationClient.RaiseInvitationStarted(hostNickname, options, _invitationTime);
    }

    private void RecordTitle(object? sender, PropertyChangedEventArgs e)
    {
        _shownTitles.Add(_invitation.TitleText);
    }
}
