using System;
using System.Linq;
using Bastion.Contracts.Chat;
using Bastion.Contracts.Sessions;
using Bastion.Domain.Chat;
using Bastion.Server.Application.Chat;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Chat;
using Bastion.Server.Host.Tests.Fakes;
using CoreWCF;
using Xunit;
using MessageSummary = (long MessageId, string? SenderNickname, string? Text, System.DateTime SentAt, bool IsOwn);

namespace Bastion.Server.Host.Tests.Chat;

public sealed class TestChatService
{
    private const string SessionToken = "open-session-token";
    private const string Text = "Good game!";
    private const string OwnNickname = "luis_quo";
    private const string RivalNickname = "marta_muros";
    private const string RivalText = "Thanks, again?";
    private const int OwnAccountId = 7;
    private const int RivalAccountId = 9;
    private const int MatchId = 1077;
    private const long OwnMessageId = 501;
    private const long RivalMessageId = 502;
    private const int ConnectedPlayerCount = 12;
    private const ChatRejection UnknownRejection = (ChatRejection)99;

    private static readonly DateTime _now = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _ownSentAt = new(2026, 12, 9, 17, 58, 0, DateTimeKind.Utc);
    private static readonly DateTime _rivalSentAt = new(2026, 12, 9, 17, 59, 0, DateTimeKind.Utc);
    private static readonly DateTime _muteEnd = new(2026, 12, 10, 18, 0, 0, DateTimeKind.Utc);
    private static readonly ConnectedPlayer _ownPlayer = new(OwnAccountId, OwnNickname);
    private static readonly ConnectedPlayer _rivalPlayer = new(RivalAccountId, RivalNickname);
    private static readonly PostedChatLine _ownLine = new(OwnMessageId, new ChatLine(_ownPlayer, Text, _ownSentAt));
    private static readonly PostedChatLine _rivalLine = new(
        RivalMessageId,
        new ChatLine(_rivalPlayer, RivalText, _rivalSentAt));

    private readonly FakeLobbyChatService _lobbyChatService = new();
    private readonly FakeMatchChatService _matchChatService = new();
    private readonly ChatService _chatService;

    public TestChatService()
    {
        var clock = new FixedTimeProvider(_now);
        _chatService = new ChatService(_lobbyChatService, _matchChatService, clock);
    }

    public static TheoryData<ChatRejection, ChatRejectionReason> Rejections => new()
    {
        { ChatRejection.InvalidMessage, ChatRejectionReason.InvalidMessage },
        { ChatRejection.Muted, ChatRejectionReason.Muted },
        { ChatRejection.BannedTerm, ChatRejectionReason.BannedTerm },
        { ChatRejection.TooFast, ChatRejectionReason.TooFast },
        { ChatRejection.NotFriends, ChatRejectionReason.NotFriends },
        { ChatRejection.PlayerNotFound, ChatRejectionReason.PlayerNotFound },
    };

    [Fact]
    public void SendChatMessage_Text_AsksWithSameTokenTextAndClockTime()
    {
        _chatService.SendChatMessage(SessionToken, Text);

        Assert.Equal((SessionToken, Text, _now), SummarizeLobbyMessageRequest());
    }

    [Fact]
    public void SendChatMessage_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action sendChatMessage = () => _chatService.SendChatMessage(null, Text);

        Assert.Throws<FaultException<InvalidSessionFault>>(sendChatMessage);
    }

    [Fact]
    public void SendChatMessage_NullText_ThrowsInvalidMessageRejection()
    {
        Action sendChatMessage = () => _chatService.SendChatMessage(SessionToken, null);

        Assert.Equal(ChatRejectionReason.InvalidMessage, RecordRejectionReason(sendChatMessage));
    }

    [Fact]
    public void SendChatMessage_InvalidSession_ThrowsInvalidSessionFault()
    {
        _lobbyChatService.Failure = new InvalidSessionException();

        Action sendChatMessage = () => _chatService.SendChatMessage(SessionToken, Text);

        Assert.Throws<FaultException<InvalidSessionFault>>(sendChatMessage);
    }

    [Fact]
    public void SendChatMessage_GuestAccount_ThrowsChannelForbiddenFault()
    {
        _lobbyChatService.Failure = new GuestAccountException();

        Action sendChatMessage = () => _chatService.SendChatMessage(SessionToken, Text);

        Assert.Throws<FaultException<ChatChannelForbiddenFault>>(sendChatMessage);
    }

    [Theory]
    [MemberData(nameof(Rejections))]
    public void SendChatMessage_Rejected_ThrowsSameReason(ChatRejection rejection, ChatRejectionReason expectedReason)
    {
        _lobbyChatService.Failure = new ChatMessageRejectedException(rejection);

        Action sendChatMessage = () => _chatService.SendChatMessage(SessionToken, Text);

        Assert.Equal(expectedReason, RecordRejectionReason(sendChatMessage));
    }

    [Fact]
    public void SendChatMessage_UnknownRejection_ThrowsArgumentOutOfRangeException()
    {
        _lobbyChatService.Failure = new ChatMessageRejectedException(UnknownRejection);

        Action sendChatMessage = () => _chatService.SendChatMessage(SessionToken, Text);

        Assert.Throws<ArgumentOutOfRangeException>(sendChatMessage);
    }

    [Fact]
    public void SendChatMessage_Muted_ThrowsMutedRejectionWithMuteEnd()
    {
        var muteStatus = new ChatMuteStatus(IsMuted: true, EndsAt: _muteEnd);
        _lobbyChatService.Failure = new ChatMessageRejectedException(muteStatus);
        Action sendChatMessage = () => _chatService.SendChatMessage(SessionToken, Text);

        Exception? exception = Record.Exception(sendChatMessage);

        var fault = exception as FaultException<ChatMessageRejectedFault>;
        Assert.Equal((ChatRejectionReason.Muted, _muteEnd), (fault?.Detail.Reason, fault?.Detail.MutedUntil));
    }

    [Fact]
    public void SendChatMessage_DatabaseFailure_ThrowsUntypedFault()
    {
        _lobbyChatService.Failure = new FakeDbException();

        Action sendChatMessage = () => _chatService.SendChatMessage(SessionToken, Text);

        Assert.Throws<FaultException>(sendChatMessage);
    }

    [Fact]
    public void SendChatMessage_DatabaseFailure_KeepsDatabaseMessageOut()
    {
        _lobbyChatService.Failure = new FakeDbException();
        Action sendChatMessage = () => _chatService.SendChatMessage(SessionToken, Text);

        Exception? exception = Record.Exception(sendChatMessage);

        Assert.DoesNotContain(FakeDbException.UnreachableDatabaseMessage, exception?.Message);
    }

    [Fact]
    public void SendChatMessage_PostedLine_ReturnsSameIdAndSendTime()
    {
        _lobbyChatService.PostedLineAnswer = _ownLine;

        ChatMessageReceipt receipt = _chatService.SendChatMessage(SessionToken, Text);

        Assert.Equal((OwnMessageId, _ownSentAt), (receipt.MessageId, receipt.SentAt));
    }

    [Fact]
    public void OpenLobbyChat_SessionToken_AsksWithSameTokenAndClockTime()
    {
        _chatService.OpenLobbyChat(SessionToken);

        Assert.Equal((SessionToken, _now), (_lobbyChatService.ReceivedSessionToken, _lobbyChatService.ReceivedNow));
    }

    [Fact]
    public void OpenLobbyChat_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action openLobbyChat = () => _chatService.OpenLobbyChat(null);

        Assert.Throws<FaultException<InvalidSessionFault>>(openLobbyChat);
    }

    [Fact]
    public void OpenLobbyChat_InvalidSession_ThrowsInvalidSessionFault()
    {
        _lobbyChatService.Failure = new InvalidSessionException();

        Action openLobbyChat = () => _chatService.OpenLobbyChat(SessionToken);

        Assert.Throws<FaultException<InvalidSessionFault>>(openLobbyChat);
    }

    [Fact]
    public void OpenLobbyChat_GuestAccount_ThrowsChannelForbiddenFault()
    {
        _lobbyChatService.Failure = new GuestAccountException();

        Action openLobbyChat = () => _chatService.OpenLobbyChat(SessionToken);

        Assert.Throws<FaultException<ChatChannelForbiddenFault>>(openLobbyChat);
    }

    [Fact]
    public void OpenLobbyChat_DatabaseFailure_ThrowsUntypedFault()
    {
        _lobbyChatService.Failure = new FakeDbException();

        Action openLobbyChat = () => _chatService.OpenLobbyChat(SessionToken);

        Assert.Throws<FaultException>(openLobbyChat);
    }

    [Fact]
    public void OpenLobbyChat_MutedHistory_ReturnsSamePlayerCountAndMute()
    {
        var muteStatus = new ChatMuteStatus(IsMuted: true, EndsAt: _muteEnd);
        _lobbyChatService.HistoryAnswer = new LobbyChatHistory([], ConnectedPlayerCount, muteStatus);

        LobbyChatLog log = _chatService.OpenLobbyChat(SessionToken);

        Assert.Equal((ConnectedPlayerCount, true, _muteEnd), (log.ConnectedPlayerCount, log.IsMuted, log.MutedUntil));
    }

    [Fact]
    public void OpenLobbyChat_History_ReturnsSameMessagesInOrder()
    {
        ChatHistoryEntry[] entries = [new(_ownLine, isOwn: true), new(_rivalLine, isOwn: false)];
        _lobbyChatService.HistoryAnswer = new LobbyChatHistory(entries, ConnectedPlayerCount, ChatMuteStatus.None);
        MessageSummary[] expectedMessages =
        [
            (OwnMessageId, OwnNickname, Text, _ownSentAt, true),
            (RivalMessageId, RivalNickname, RivalText, _rivalSentAt, false),
        ];

        LobbyChatLog log = _chatService.OpenLobbyChat(SessionToken);

        Assert.Equal(expectedMessages, SummarizeMessages(log));
    }

    [Fact]
    public void SendMatchChatMessage_Text_AsksWithSameTokenSubmissionAndClockTime()
    {
        var expectedSubmission = new MatchChatSubmission(MatchId, Text);

        _chatService.SendMatchChatMessage(SessionToken, MatchId, Text);

        Assert.Equal((SessionToken, expectedSubmission, _now), SummarizeMatchMessageRequest());
    }

    [Fact]
    public void SendMatchChatMessage_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action sendMatchChatMessage = () => _chatService.SendMatchChatMessage(null, MatchId, Text);

        Assert.Throws<FaultException<InvalidSessionFault>>(sendMatchChatMessage);
    }

    [Fact]
    public void SendMatchChatMessage_NullText_ThrowsInvalidMessageRejection()
    {
        Action sendMatchChatMessage = () => _chatService.SendMatchChatMessage(SessionToken, MatchId, null);

        Assert.Equal(ChatRejectionReason.InvalidMessage, RecordRejectionReason(sendMatchChatMessage));
    }

    [Fact]
    public void SendMatchChatMessage_InvalidSession_ThrowsInvalidSessionFault()
    {
        _matchChatService.Failure = new InvalidSessionException();

        Action sendMatchChatMessage = () => _chatService.SendMatchChatMessage(SessionToken, MatchId, Text);

        Assert.Throws<FaultException<InvalidSessionFault>>(sendMatchChatMessage);
    }

    [Fact]
    public void SendMatchChatMessage_NotInMatch_ThrowsChannelForbiddenFault()
    {
        _matchChatService.Failure = new ChatChannelForbiddenException();

        Action sendMatchChatMessage = () => _chatService.SendMatchChatMessage(SessionToken, MatchId, Text);

        Assert.Throws<FaultException<ChatChannelForbiddenFault>>(sendMatchChatMessage);
    }

    [Fact]
    public void SendMatchChatMessage_BannedTerm_ThrowsBannedTermRejection()
    {
        _matchChatService.Failure = new ChatMessageRejectedException(ChatRejection.BannedTerm);

        Action sendMatchChatMessage = () => _chatService.SendMatchChatMessage(SessionToken, MatchId, Text);

        Assert.Equal(ChatRejectionReason.BannedTerm, RecordRejectionReason(sendMatchChatMessage));
    }

    [Fact]
    public void SendMatchChatMessage_MatchRepositoryFailure_ThrowsUntypedFault()
    {
        _matchChatService.Failure = new MatchRepositoryException();

        Action sendMatchChatMessage = () => _chatService.SendMatchChatMessage(SessionToken, MatchId, Text);

        Assert.Throws<FaultException>(sendMatchChatMessage);
    }

    [Fact]
    public void SendMatchChatMessage_DatabaseFailure_ThrowsUntypedFault()
    {
        _matchChatService.Failure = new FakeDbException();

        Action sendMatchChatMessage = () => _chatService.SendMatchChatMessage(SessionToken, MatchId, Text);

        Assert.Throws<FaultException>(sendMatchChatMessage);
    }

    [Fact]
    public void SendMatchChatMessage_PostedLine_ReturnsSameIdAndSendTime()
    {
        _matchChatService.PostedLineAnswer = _ownLine;

        ChatMessageReceipt receipt = _chatService.SendMatchChatMessage(SessionToken, MatchId, Text);

        Assert.Equal((OwnMessageId, _ownSentAt), (receipt.MessageId, receipt.SentAt));
    }

    private static ChatRejectionReason? RecordRejectionReason(Action operation)
    {
        Exception? exception = Record.Exception(operation);
        var rejection = exception as FaultException<ChatMessageRejectedFault>;
        return rejection?.Detail.Reason;
    }

    private static MessageSummary[] SummarizeMessages(LobbyChatLog log)
    {
        LobbyChatMessage[] messages = log.Messages ?? [];
        return
        [
            .. messages
                .Select(message => (message.MessageId, message.SenderNickname, message.Text, message.SentAt, message.IsOwn)),
        ];
    }

    private (string, string, DateTime) SummarizeLobbyMessageRequest()
    {
        return (_lobbyChatService.ReceivedSessionToken, _lobbyChatService.ReceivedText, _lobbyChatService.ReceivedNow);
    }

    private (string, MatchChatSubmission, DateTime) SummarizeMatchMessageRequest()
    {
        return (_matchChatService.ReceivedSessionToken, _matchChatService.ReceivedSubmission, _matchChatService.ReceivedNow);
    }
}
