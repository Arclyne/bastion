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
    private const string NewHostNickname = "ana_alfil";
    private const int InvitationSeconds = 60;
    private const int TenSeconds = 10;

    private static readonly DateTimeOffset _now = new(2026, 11, 19, 18, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan _invitationTime = TimeSpan.FromSeconds(InvitationSeconds);
    private static readonly TimeSpan _tenSeconds = TimeSpan.FromSeconds(TenSeconds);
    private static readonly TimeSpan _oneSecond = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan _goneNoticeTime = TimeSpan.FromSeconds(RoomInvitationViewModel.GoneNoticeSeconds);

    private readonly FakeRoomInvitationClient _invitationClient = new();
    private readonly ManualTimeProvider _timeProvider = new(_now);
    private readonly List<string> _shownTitles = [];
    private readonly RoomInvitationViewModel _invitation;

    public static TheoryData<Exception> Failures { get; } =
    [
        new ServerUnreachableException(),
        new ConnectionLostException(),
        new ServerErrorException(),
    ];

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
    public void InvitationStarted_ShownHostAgain_CountsFromTheStart()
    {
        InviteByHost(PrivateRoomSampleFactory.HostNickname);
        string fullTimeText = _invitation.DetailText;
        _timeProvider.Advance(_tenSeconds);

        InviteByHost(PrivateRoomSampleFactory.HostNickname);

        Assert.Equal(fullTimeText, _invitation.DetailText);
    }

    [Fact]
    public void InvitationStarted_FromHost_ShowsTheTimeLeft()
    {
        InviteByHost(PrivateRoomSampleFactory.HostNickname);

        string expectedSeconds = InvitationSeconds.ToString(CultureInfo.CurrentCulture);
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

    [Fact]
    public async Task Accept_NoChallenge_SendsNothing()
    {
        _timeProvider.Advance(RoomInvitationViewModel.PauseBeforeAnswer);

        await _invitation.Accept();

        Assert.Empty(_invitationClient.AcceptedHostNicknames);
    }

    [Fact]
    public async Task Decline_NoChallenge_DoesNotThrow()
    {
        _timeProvider.Advance(RoomInvitationViewModel.PauseBeforeAnswer);

        Exception? failure = await Record.ExceptionAsync(_invitation.Decline);

        Assert.Null(failure);
    }

    [Fact]
    public async Task Accept_GoneNoticeWithAnotherChallengeWaiting_SendsNothing()
    {
        ShowGoneNoticeWithAnotherChallengeWaiting();

        await _invitation.Accept();

        Assert.Empty(_invitationClient.AcceptedHostNicknames);
    }

    [Fact]
    public async Task Decline_GoneNoticeWithAnotherChallengeWaiting_KeepsTheOther()
    {
        ShowGoneNoticeWithAnotherChallengeWaiting();

        await _invitation.Decline();

        _timeProvider.Advance(_goneNoticeTime);
        Assert.Contains(OtherHostNickname, _invitation.TitleText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InvitationStarted_AfterAcceptingOneOfTwo_ShowsTheNewHost()
    {
        InviteByHost(PrivateRoomSampleFactory.HostNickname);
        InviteByHost(OtherHostNickname);
        _invitationClient.NextRoom = PrivateRoomSampleFactory.CreateWithGuest(isGuestReady: false);
        _timeProvider.Advance(RoomInvitationViewModel.PauseBeforeAnswer);
        await _invitation.Accept();

        InviteByHost(NewHostNickname);

        Assert.Contains(NewHostNickname, _invitation.TitleText, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task Decline_ServerDidNotAnswer_ShowsTheFailure(Exception failure)
    {
        ShowChallengeReadyToAnswer();
        _invitationClient.Failure = failure;

        await _invitation.Decline();

        Assert.Equal(Strings.RoomInvitationFailed, _invitation.ErrorText);
    }

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task Decline_ServerDidNotAnswer_AllowsAnotherTry(Exception failure)
    {
        ShowChallengeReadyToAnswer();
        _invitationClient.Failure = failure;

        await _invitation.Decline();

        Assert.True(_invitation.CanAnswer);
    }

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task Accept_ServerDidNotAnswer_AllowsAnotherTry(Exception failure)
    {
        ShowChallengeReadyToAnswer();
        _invitationClient.Failure = failure;

        await _invitation.Accept();

        Assert.True(_invitation.CanAnswer);
    }

    [Fact]
    public async Task Decline_ChallengeAlreadyEnded_HidesTheToast()
    {
        ShowChallengeReadyToAnswer();
        _invitationClient.Failure = CreateNoLongerValid();

        await _invitation.Decline();

        Assert.False(_invitation.IsToastVisible);
    }

    [Fact]
    public async Task Decline_WhileSending_CannotBeAnsweredAgain()
    {
        ShowChallengeReadyToAnswer();
        bool canAnswerMeanwhile = true;
        _invitationClient.AnswerArrived = () => canAnswerMeanwhile = _invitation.CanAnswer;

        await _invitation.Decline();

        Assert.False(canAnswerMeanwhile);
    }

    [Fact]
    public async Task Accept_WhileSending_CannotBeAnsweredAgain()
    {
        ShowChallengeReadyToAnswer();
        bool canAnswerMeanwhile = true;
        _invitationClient.NextRoom = PrivateRoomSampleFactory.CreateWithGuest(isGuestReady: false);
        _invitationClient.AnswerArrived = () => canAnswerMeanwhile = _invitation.CanAnswer;

        await _invitation.Accept();

        Assert.False(canAnswerMeanwhile);
    }

    [Fact]
    public async Task Accept_PlayerSearchingMatch_ShowsTheReason()
    {
        ShowChallengeReadyToAnswer();
        _invitationClient.Failure = new RoomRejectedException(
            RoomRejection.SearchingMatch,
            TimeSpan.Zero,
            new InvalidOperationException());

        await _invitation.Accept();

        Assert.Equal(Strings.RoomBusySearching, _invitation.ErrorText);
    }

    [Fact]
    public async Task Accept_NoLongerValidWithAnotherWaiting_ShowsTheOtherAfterTheNotice()
    {
        ShowChallengeReadyToAnswer();
        InviteByHost(OtherHostNickname);
        _invitationClient.Failure = CreateNoLongerValid();
        await _invitation.Accept();

        _timeProvider.Advance(_goneNoticeTime);

        Assert.Contains(OtherHostNickname, _invitation.TitleText, StringComparison.Ordinal);
    }

    [Fact]
    public void InvitationEnded_TheOneWaiting_KeepsShowingTheFirst()
    {
        ShowChallengeReadyToAnswer();
        InviteByHost(OtherHostNickname);

        _invitationClient.RaiseInvitationEnded(
            OtherHostNickname,
            PrivateRoomSampleFactory.GuestNickname,
            InvitationEndReason.Withdrawn);

        Assert.Contains(PrivateRoomSampleFactory.HostNickname, _invitation.TitleText, StringComparison.Ordinal);
    }

    [Fact]
    public void InvitationStarted_AfterItsLifetime_LeavesNoDetail()
    {
        InviteByHost(PrivateRoomSampleFactory.HostNickname);

        _timeProvider.Advance(_invitationTime);

        Assert.Empty(_invitation.DetailText);
    }

    [Fact]
    public void InvitationEnded_OneSecondAfterTheNotice_KeepsShowingIt()
    {
        InviteByHost(PrivateRoomSampleFactory.HostNickname);
        WithdrawInvitation(PrivateRoomSampleFactory.HostNickname);

        _timeProvider.Advance(_oneSecond);

        Assert.True(_invitation.IsToastVisible);
    }

    [Fact]
    public void InvitationEnded_NoticeFinished_ForgetsTheNotice()
    {
        InviteByHost(PrivateRoomSampleFactory.HostNickname);
        WithdrawInvitation(PrivateRoomSampleFactory.HostNickname);

        _timeProvider.Advance(_goneNoticeTime);

        Assert.Equal((false, 0), (_invitation.IsGone, _timeProvider.CountActiveTimers()));
    }

    [Fact]
    public void InvitationEnded_AnotherOneWaiting_ShowsItAsValidAfterTheNotice()
    {
        ShowGoneNoticeWithAnotherChallengeWaiting();

        _timeProvider.Advance(_goneNoticeTime);

        Assert.Equal((true, false), (_invitation.IsToastVisible, _invitation.IsGone));
    }

    [Fact]
    public void InvitationEnded_TheOneWaitingExpiresWithTheNotice_HidesTheToast()
    {
        InviteByHost(PrivateRoomSampleFactory.HostNickname);
        _timeProvider.Advance(_goneNoticeTime);
        InviteByHost(OtherHostNickname);
        _timeProvider.Advance(_invitationTime - _goneNoticeTime);

        _timeProvider.Advance(_goneNoticeTime);

        Assert.False(_invitation.IsToastVisible);
    }

    [Fact]
    public void InvitationStarted_DuringTheNotice_ShowsTheNewHost()
    {
        InviteByHost(PrivateRoomSampleFactory.HostNickname);
        WithdrawInvitation(PrivateRoomSampleFactory.HostNickname);

        InviteByHost(NewHostNickname);

        Assert.Contains(NewHostNickname, _invitation.TitleText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InvitationStarted_SameWaitingHostAgain_KeepsOnlyOne()
    {
        InviteByHost(PrivateRoomSampleFactory.HostNickname);
        InviteByHost(OtherHostNickname);
        InviteByHost(OtherHostNickname);
        await DeclineShownChallenge();

        await DeclineShownChallenge();

        Assert.False(_invitation.IsToastVisible);
    }

    [Fact]
    public async Task Accept_ChallengeEndsAndTimePassesDuringTheAnswer_HidesTheToast()
    {
        ShowChallengeReadyToAnswer();
        bool isVisibleDuringTheAnswer = true;
        _invitationClient.NextRoom = PrivateRoomSampleFactory.CreateWithGuest(isGuestReady: false);
        _invitationClient.AnswerArrived = () => isVisibleDuringTheAnswer = EndShownChallengeAndWait();

        await _invitation.Accept();

        Assert.False(isVisibleDuringTheAnswer);
    }

    [Fact]
    public void HasError_ChallengeJustShown_IsFalse()
    {
        InviteByHost(PrivateRoomSampleFactory.HostNickname);

        Assert.False(_invitation.HasError);
    }

    private bool EndShownChallengeAndWait()
    {
        WithdrawInvitation(PrivateRoomSampleFactory.HostNickname);
        _timeProvider.Advance(_oneSecond);
        return _invitation.IsToastVisible;
    }

    private Task DeclineShownChallenge()
    {
        _timeProvider.Advance(RoomInvitationViewModel.PauseBeforeAnswer);
        return _invitation.Decline();
    }

    private void WithdrawInvitation(string hostNickname)
    {
        _invitationClient.RaiseInvitationEnded(
            hostNickname,
            PrivateRoomSampleFactory.GuestNickname,
            InvitationEndReason.Withdrawn);
    }

    private static InvitationRejectedException CreateNoLongerValid()
    {
        return new InvitationRejectedException(
            InvitationRejection.NoLongerValid,
            TimeSpan.Zero,
            new InvalidOperationException());
    }

    private void ShowChallengeReadyToAnswer()
    {
        InviteByHost(PrivateRoomSampleFactory.HostNickname);
        _timeProvider.Advance(RoomInvitationViewModel.PauseBeforeAnswer);
    }

    private void ShowGoneNoticeWithAnotherChallengeWaiting()
    {
        InviteByHost(PrivateRoomSampleFactory.HostNickname);
        InviteByHost(OtherHostNickname);
        _invitationClient.RaiseInvitationEnded(
            PrivateRoomSampleFactory.HostNickname,
            PrivateRoomSampleFactory.GuestNickname,
            InvitationEndReason.Withdrawn);
        _timeProvider.Advance(RoomInvitationViewModel.PauseBeforeAnswer);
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
