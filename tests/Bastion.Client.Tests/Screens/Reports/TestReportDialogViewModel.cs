using System;
using System.Globalization;
using System.ServiceModel;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Reports;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens.Reports;
using Bastion.Client.Tests.Fakes;
using Bastion.Domain.Moderation;
using Xunit;

namespace Bastion.Client.Tests.Screens.Reports;

public sealed class TestReportDialogViewModel
{
    private const string SessionToken = "session-token";
    private const string OwnNickname = "luis_quo";
    private const string ReportedNickname = "kobo";
    private const string PreferredLanguage = "es-MX";
    private const string RoomCode = "K7P2QX";
    private const string PaddedDescription = "  Me insultó en el chat.  ";
    private const string TrimmedDescription = "Me insultó en el chat.";
    private const int MatchId = 42;
    private const int RemainingWaitMinutes = 37;

    private readonly FakeReportClient _reportClient = new FakeReportClient();

    [Fact]
    public void OpenFromRoom_GuestSession_StaysClosed()
    {
        ReportDialogViewModel dialog = CreateDialog(isGuest: true);

        dialog.OpenFromRoom(ReportedNickname, RoomCode);

        Assert.False(dialog.IsOpen);
    }

    [Fact]
    public void OpenFromRoom_RegisteredSession_NamesTheRoomAsEvidence()
    {
        ReportDialogViewModel dialog = CreateDialog(isGuest: false);
        string expectedEvidence = string.Format(CultureInfo.CurrentCulture, Strings.ReportRoomFormat, RoomCode);

        dialog.OpenFromRoom(ReportedNickname, RoomCode);

        Assert.Equal(expectedEvidence, dialog.EvidenceText);
    }

    [Fact]
    public void OpenFromLobbyChat_AnyPlayer_NamesTheLobbyChatAsOrigin()
    {
        ReportDialogViewModel dialog = CreateDialog(isGuest: false);

        dialog.OpenFromLobbyChat(ReportedNickname);

        Assert.Equal(Strings.ReportFromLobbyChat, dialog.OriginText);
    }

    [Fact]
    public void OpenFromLobbyChat_GuestSession_StaysClosed()
    {
        ReportDialogViewModel dialog = CreateDialog(isGuest: true);

        dialog.OpenFromLobbyChat(ReportedNickname);

        Assert.False(dialog.IsOpen);
    }

    [Fact]
    public void OpenFromFriends_AnyPlayer_SaysThereIsNoEvidence()
    {
        ReportDialogViewModel dialog = CreateDialog(isGuest: false);

        dialog.OpenFromFriends(ReportedNickname);

        Assert.Equal(Strings.ReportEvidenceNone, dialog.EvidenceText);
    }

    [Fact]
    public void OpenFromProfile_AnyPlayer_SaysItComesFromTheProfile()
    {
        ReportDialogViewModel dialog = CreateDialog(isGuest: false);

        dialog.OpenFromProfile(ReportedNickname);

        Assert.Equal(Strings.ReportFromProfile, dialog.OriginText);
    }

    [Fact]
    public void OpenFromMatch_AfterEarlierReport_ClearsTheReason()
    {
        ReportDialogViewModel dialog = CreateDialog(isGuest: false);
        dialog.OpenFromFriends(ReportedNickname);
        dialog.SelectReason(ReportedConduct.Cheating);

        dialog.OpenFromMatch(ReportedNickname, MatchId);

        Assert.DoesNotContain(dialog.Reasons, reason => reason.IsSelected);
    }

    [Fact]
    public void SelectReason_Cheating_SelectsOnlyCheating()
    {
        ReportDialogViewModel dialog = CreateDialog(isGuest: false);
        dialog.OpenFromFriends(ReportedNickname);

        dialog.SelectReason(ReportedConduct.Cheating);

        Assert.Single(dialog.Reasons, reason => reason.IsSelected && reason.Conduct == ReportedConduct.Cheating);
    }

    [Fact]
    public void DescriptionText_OverTheLimit_IsTooLong()
    {
        ReportDialogViewModel dialog = CreateDialog(isGuest: false);

        dialog.DescriptionText = new string('a', ReportPolicy.MaximumDescriptionLength + 1);

        Assert.True(dialog.IsDescriptionTooLong);
    }

    [Fact]
    public async Task Send_WithoutReason_AsksForAReason()
    {
        ReportDialogViewModel dialog = CreateDialog(isGuest: false);
        dialog.OpenFromFriends(ReportedNickname);

        await dialog.Send();

        Assert.Equal(Strings.ReportChooseReason, dialog.ReasonErrorText);
    }

    [Fact]
    public async Task Send_WithoutReason_DoesNotCallTheServer()
    {
        ReportDialogViewModel dialog = CreateDialog(isGuest: false);
        dialog.OpenFromFriends(ReportedNickname);

        await dialog.Send();

        Assert.Empty(_reportClient.Requests);
    }

    [Fact]
    public async Task Send_DescriptionTooLong_DoesNotCallTheServer()
    {
        ReportDialogViewModel dialog = CreateDialog(isGuest: false);
        dialog.OpenFromFriends(ReportedNickname);
        dialog.SelectReason(ReportedConduct.Harassment);
        dialog.DescriptionText = new string('a', ReportPolicy.MaximumDescriptionLength + 1);

        await dialog.Send();

        Assert.Empty(_reportClient.Requests);
    }

    [Fact]
    public async Task Send_FromMatch_SendsTheMatch()
    {
        ReportDialogViewModel dialog = CreateOpenDialog();
        dialog.OpenFromMatch(ReportedNickname, MatchId);
        dialog.SelectReason(ReportedConduct.Harassment);

        await dialog.Send();

        Assert.Equal(MatchId, _reportClient.Requests[0].MatchId);
    }

    [Fact]
    public async Task Send_FromRoom_MarksTheRoom()
    {
        ReportDialogViewModel dialog = CreateOpenDialog();
        dialog.OpenFromRoom(ReportedNickname, RoomCode);
        dialog.SelectReason(ReportedConduct.Harassment);

        await dialog.Send();

        Assert.True(_reportClient.Requests[0].IsFromRoom);
    }

    [Fact]
    public async Task Send_FromRoomAfterMatch_SendsNoMatch()
    {
        ReportDialogViewModel dialog = CreateOpenDialog();
        dialog.OpenFromMatch(ReportedNickname, MatchId);
        dialog.OpenFromRoom(ReportedNickname, RoomCode);
        dialog.SelectReason(ReportedConduct.Harassment);

        await dialog.Send();

        Assert.Null(_reportClient.Requests[0].MatchId);
    }

    [Fact]
    public async Task Send_PaddedDescription_SendsItTrimmed()
    {
        ReportDialogViewModel dialog = CreateOpenDialog();
        dialog.DescriptionText = PaddedDescription;

        await dialog.Send();

        Assert.Equal(TrimmedDescription, _reportClient.Requests[0].Description);
    }

    [Fact]
    public async Task Send_Accepted_ShowsTheSentAnswer()
    {
        ReportDialogViewModel dialog = CreateOpenDialog();

        await dialog.Send();

        Assert.Equal(Strings.ReportSentTitle, dialog.AnswerTitleText);
    }

    [Fact]
    public async Task Send_Duplicate_SaysItWasAlreadyReported()
    {
        ReportDialogViewModel dialog = CreateOpenDialog();
        _reportClient.Failure = CreateRejection(ReportRejection.Duplicate);

        await dialog.Send();

        Assert.Equal(Strings.ReportDuplicateTitle, dialog.AnswerTitleText);
    }

    [Fact]
    public async Task Send_Throttled_SaysTheWaitInMinutes()
    {
        ReportDialogViewModel dialog = CreateOpenDialog();
        _reportClient.Failure = CreateRejection(ReportRejection.Throttled);
        string expectedMessage = string.Format(
            CultureInfo.CurrentCulture,
            Strings.ReportThrottledMessageFormat,
            RemainingWaitMinutes);

        await dialog.Send();

        Assert.Equal(expectedMessage, dialog.AnswerMessageText);
    }

    [Fact]
    public async Task Send_ServerError_OffersToGoBackToTheForm()
    {
        ReportDialogViewModel dialog = CreateOpenDialog();
        _reportClient.Failure = new ServerErrorException(new FaultException());

        await dialog.Send();

        Assert.True(dialog.IsAnswerBackToForm);
    }

    [Fact]
    public async Task AcknowledgeAnswer_AfterServerError_ShowsTheForm()
    {
        ReportDialogViewModel dialog = CreateOpenDialog();
        _reportClient.Failure = new ServerErrorException(new FaultException());
        await dialog.Send();

        dialog.AcknowledgeAnswer();

        Assert.True(dialog.IsFormShown);
    }

    [Fact]
    public async Task AcknowledgeAnswer_AfterServerError_KeepsTheDescription()
    {
        ReportDialogViewModel dialog = CreateOpenDialog();
        dialog.DescriptionText = TrimmedDescription;
        _reportClient.Failure = new ServerErrorException(new FaultException());
        await dialog.Send();

        dialog.AcknowledgeAnswer();

        Assert.Equal(TrimmedDescription, dialog.DescriptionText);
    }

    [Fact]
    public async Task Send_InvalidTarget_SaysThePlayerIsUnavailable()
    {
        ReportDialogViewModel dialog = CreateOpenDialog();
        _reportClient.Failure = CreateRejection(ReportRejection.InvalidTarget);

        await dialog.Send();

        Assert.Equal(Strings.ReportUnavailableMessage, dialog.AnswerMessageText);
    }

    [Fact]
    public async Task Send_InvalidDescription_OffersToGoBackToTheForm()
    {
        ReportDialogViewModel dialog = CreateOpenDialog();
        _reportClient.Failure = CreateRejection(ReportRejection.InvalidDescription);

        await dialog.Send();

        Assert.True(dialog.IsAnswerBackToForm);
    }

    [Fact]
    public async Task Send_ServerUnreachable_OffersToGoBackToTheForm()
    {
        ReportDialogViewModel dialog = CreateOpenDialog();
        _reportClient.Failure = new ServerUnreachableException(new CommunicationException());

        await dialog.Send();

        Assert.True(dialog.IsAnswerBackToForm);
    }

    [Fact]
    public async Task Send_InvalidSession_SaysTheSessionEnded()
    {
        ReportDialogViewModel dialog = CreateOpenDialog();
        _reportClient.Failure = new InvalidSessionException(new FaultException());

        await dialog.Send();

        Assert.Equal(Strings.ReportSessionEndedMessage, dialog.AnswerMessageText);
    }

    [Fact]
    public async Task Send_ConnectionLost_SaysTheOutcomeIsUnknown()
    {
        ReportDialogViewModel dialog = CreateOpenDialog();
        _reportClient.Failure = new ConnectionLostException(new CommunicationException());

        await dialog.Send();

        Assert.Equal(Strings.ReportUnknownTitle, dialog.AnswerTitleText);
    }

    [Fact]
    public async Task AcknowledgeAnswer_AfterSent_ClosesTheDialog()
    {
        ReportDialogViewModel dialog = CreateOpenDialog();
        await dialog.Send();

        dialog.AcknowledgeAnswer();

        Assert.False(dialog.IsOpen);
    }

    private static ReportRejectedException CreateRejection(ReportRejection rejection)
    {
        return new ReportRejectedException(rejection, RemainingWaitMinutes, new FaultException());
    }

    private ReportDialogViewModel CreateOpenDialog()
    {
        ReportDialogViewModel dialog = CreateDialog(isGuest: false);
        dialog.OpenFromFriends(ReportedNickname);
        dialog.SelectReason(ReportedConduct.OffensiveLanguage);
        return dialog;
    }

    private ReportDialogViewModel CreateDialog(bool isGuest)
    {
        var session = new LoggedInSession(SessionToken, OwnNickname, PreferredLanguage)
        {
            IsGuest = isGuest,
        };
        Func<ReportDialogViewModel> createDialog = () => new ReportDialogViewModel(session, _reportClient);
        return InlineUiContext.CreateViewModel(createDialog);
    }
}
