using System;
using System.ServiceModel;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Chat;
using Bastion.Client.Networking.Notifications;
using Bastion.Client.Networking.Reports;
using Bastion.Client.Tests.Fakes;
using Bastion.Contracts.Chat;
using Xunit;
using LobbyCallSummary = (string? Operation, string? SessionToken, string? Text);
using MatchCallSummary = (string? Operation, string? SessionToken, int MatchId, string? Text);

namespace Bastion.Client.Tests.Chat;

public sealed class TestChatClient
{
    private const string SessionToken = "session-token";
    private const string MessageText = "hello";
    private const string SenderNickname = "marta_muros";
    private const int MatchId = 21;
    private const int ConnectedPlayerCount = 14;
    private const ChatRejectionReason UnknownReason = (ChatRejectionReason)99;

    private static readonly DateTime _sentAt = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _mutedUntil = new(2026, 12, 9, 19, 0, 0, DateTimeKind.Utc);

    private readonly FakeChatService _service = new();
    private readonly FakeNotificationClient _notificationClient = new();
    private readonly ChatClient _chatClient;
    private EventArgs? _receivedEventArgs;

    public TestChatClient()
    {
        var channel = new FakeServiceChannel<IChatService>(_service);
        _chatClient = new ChatClient(channel, _notificationClient);
    }

    public static TheoryData<ChatRejectionReason> RejectionReasons =>
        EnumTheoryData.ListAllValues<ChatRejectionReason>();

    [Theory]
    [MemberData(nameof(RejectionReasons))]
    public void SendLobbyChatMessage_RejectedFault_ThrowsSameRejection(ChatRejectionReason reason)
    {
        var fault = new ChatMessageRejectedFault { Reason = reason };
        _service.Failure = new FaultException<ChatMessageRejectedFault>(fault);
        Action sendLobbyChatMessage = () => _chatClient.SendLobbyChatMessage(SessionToken, MessageText);

        Exception? exception = Record.Exception(sendLobbyChatMessage);

        var rejected = exception as ChatMessageRejectedException;
        Assert.Equal(reason.ToString(), rejected?.Rejection.ToString());
    }

    [Fact]
    public void SendLobbyChatMessage_UnknownRejectionReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new ChatMessageRejectedFault { Reason = UnknownReason };
        _service.Failure = new FaultException<ChatMessageRejectedFault>(fault);

        Action sendLobbyChatMessage = () => _chatClient.SendLobbyChatMessage(SessionToken, MessageText);

        Assert.Throws<ArgumentOutOfRangeException>(sendLobbyChatMessage);
    }

    [Fact]
    public void SendLobbyChatMessage_MutedFault_KeepsMuteEnd()
    {
        var fault = new ChatMessageRejectedFault { Reason = ChatRejectionReason.Muted, MutedUntil = _mutedUntil };
        _service.Failure = new FaultException<ChatMessageRejectedFault>(fault);
        Action sendLobbyChatMessage = () => _chatClient.SendLobbyChatMessage(SessionToken, MessageText);

        Exception? exception = Record.Exception(sendLobbyChatMessage);

        var rejected = exception as ChatMessageRejectedException;
        Assert.Equal(_mutedUntil, rejected?.MutedUntil);
    }

    [Fact]
    public void SendLobbyChatMessage_ChannelForbiddenFault_ThrowsChatChannelForbiddenException()
    {
        _service.Failure = new FaultException<ChatChannelForbiddenFault>(new ChatChannelForbiddenFault());

        Action sendLobbyChatMessage = () => _chatClient.SendLobbyChatMessage(SessionToken, MessageText);

        Assert.Throws<ChatChannelForbiddenException>(sendLobbyChatMessage);
    }

    [Fact]
    public void SendLobbyChatMessage_UntypedFault_ThrowsServerErrorException()
    {
        _service.Failure = new FaultException();

        Action sendLobbyChatMessage = () => _chatClient.SendLobbyChatMessage(SessionToken, MessageText);

        Assert.Throws<ServerErrorException>(sendLobbyChatMessage);
    }

    [Fact]
    public void SendLobbyChatMessage_LostConnection_ThrowsConnectionLostException()
    {
        _service.Failure = new CommunicationException();

        Action sendLobbyChatMessage = () => _chatClient.SendLobbyChatMessage(SessionToken, MessageText);

        Assert.Throws<ConnectionLostException>(sendLobbyChatMessage);
    }

    [Fact]
    public void SendLobbyChatMessage_TimedOut_ThrowsConnectionLostException()
    {
        _service.Failure = new TimeoutException();

        Action sendLobbyChatMessage = () => _chatClient.SendLobbyChatMessage(SessionToken, MessageText);

        Assert.Throws<ConnectionLostException>(sendLobbyChatMessage);
    }

    [Fact]
    public void SendLobbyChatMessage_NullSessionToken_ThrowsArgumentNullException()
    {
        Action sendLobbyChatMessage = () => _chatClient.SendLobbyChatMessage(null!, MessageText);

        Assert.Throws<ArgumentNullException>("sessionToken", sendLobbyChatMessage);
    }

    [Fact]
    public void SendLobbyChatMessage_NullText_ThrowsArgumentNullException()
    {
        Action sendLobbyChatMessage = () => _chatClient.SendLobbyChatMessage(SessionToken, null!);

        Assert.Throws<ArgumentNullException>("text", sendLobbyChatMessage);
    }

    [Fact]
    public void SendLobbyChatMessage_AnyText_SendsTokenAndText()
    {
        LobbyCallSummary expectedCall = (nameof(IChatService.SendChatMessage), SessionToken, MessageText);

        _chatClient.SendLobbyChatMessage(SessionToken, MessageText);

        Assert.Equal(expectedCall, (_service.ReceivedOperation, _service.ReceivedSessionToken, _service.ReceivedText));
    }

    [Fact]
    public void SendLobbyChatMessage_ServerReceipt_ReturnsSentTime()
    {
        _service.ReceiptAnswer = new ChatMessageReceipt { SentAt = _sentAt };

        DateTime sentAt = _chatClient.SendLobbyChatMessage(SessionToken, MessageText);

        Assert.Equal(_sentAt, sentAt);
    }

    [Fact]
    public void SendMatchChatMessage_NullSessionToken_ThrowsArgumentNullException()
    {
        Action sendMatchChatMessage = () => _chatClient.SendMatchChatMessage(null!, MatchId, MessageText);

        Assert.Throws<ArgumentNullException>("sessionToken", sendMatchChatMessage);
    }

    [Fact]
    public void SendMatchChatMessage_NullText_ThrowsArgumentNullException()
    {
        Action sendMatchChatMessage = () => _chatClient.SendMatchChatMessage(SessionToken, MatchId, null!);

        Assert.Throws<ArgumentNullException>("text", sendMatchChatMessage);
    }

    [Fact]
    public void SendMatchChatMessage_AnyText_SendsTokenMatchAndText()
    {
        MatchCallSummary expectedCall = (nameof(IChatService.SendMatchChatMessage), SessionToken, MatchId, MessageText);

        _chatClient.SendMatchChatMessage(SessionToken, MatchId, MessageText);

        Assert.Equal(expectedCall, SummarizeMatchCall());
    }

    [Fact]
    public void SendMatchChatMessage_ServerReceipt_ReturnsSentTime()
    {
        _service.ReceiptAnswer = new ChatMessageReceipt { SentAt = _sentAt };

        DateTime sentAt = _chatClient.SendMatchChatMessage(SessionToken, MatchId, MessageText);

        Assert.Equal(_sentAt, sentAt);
    }

    [Fact]
    public void OpenLobbyChat_NullSessionToken_ThrowsArgumentNullException()
    {
        Action openLobbyChat = () => _chatClient.OpenLobbyChat(null!);

        Assert.Throws<ArgumentNullException>("sessionToken", openLobbyChat);
    }

    [Fact]
    public void OpenLobbyChat_AnyToken_SendsTheSessionToken()
    {
        _chatClient.OpenLobbyChat(SessionToken);

        Assert.Equal(SessionToken, _service.ReceivedSessionToken);
    }

    [Fact]
    public void OpenLobbyChat_ServerLog_KeepsTheMessage()
    {
        _service.LogAnswer = CreateLog();
        var expectedMessage = new ChatMessage(new ChatAuthor(SenderNickname, isOwn: true), MessageText, _sentAt);

        LobbyChatTranscript transcript = _chatClient.OpenLobbyChat(SessionToken);

        Assert.Equal(expectedMessage, transcript.Messages[0]);
    }

    [Fact]
    public void OpenLobbyChat_MessageWithoutTexts_UsesEmptyTexts()
    {
        _service.LogAnswer = new LobbyChatLog { Messages = [new LobbyChatMessage { SentAt = _sentAt }] };
        var expectedMessage = new ChatMessage(new ChatAuthor(string.Empty, isOwn: false), string.Empty, _sentAt);

        LobbyChatTranscript transcript = _chatClient.OpenLobbyChat(SessionToken);

        Assert.Equal(expectedMessage, transcript.Messages[0]);
    }

    [Fact]
    public void OpenLobbyChat_ServerLog_KeepsConnectedPlayerCount()
    {
        _service.LogAnswer = CreateLog();

        LobbyChatTranscript transcript = _chatClient.OpenLobbyChat(SessionToken);

        Assert.Equal(ConnectedPlayerCount, transcript.ConnectedPlayerCount);
    }

    [Fact]
    public void OpenLobbyChat_MutedLog_KeepsMuteStatus()
    {
        _service.LogAnswer = CreateLog();

        LobbyChatTranscript transcript = _chatClient.OpenLobbyChat(SessionToken);

        Assert.Equal(new ChatMuteStatus(true, _mutedUntil), transcript.MuteStatus);
    }

    [Fact]
    public void MatchChatMessageReceived_Subscribed_ReceivesTheNotification()
    {
        MatchChatMessageReceivedEventArgs message = CreateMatchMessage();
        _chatClient.MatchChatMessageReceived += RecordEvent;

        _notificationClient.RaiseMatchChatMessageReceived(message);

        Assert.Same(message, _receivedEventArgs);
    }

    [Fact]
    public void MatchChatMessageReceived_Unsubscribed_IgnoresTheNotification()
    {
        _chatClient.MatchChatMessageReceived += RecordEvent;
        _chatClient.MatchChatMessageReceived -= RecordEvent;

        _notificationClient.RaiseMatchChatMessageReceived(CreateMatchMessage());

        Assert.Null(_receivedEventArgs);
    }

    [Fact]
    public void SanctionApplied_Subscribed_ReceivesTheNotification()
    {
        var sanction = new SanctionAppliedEventArgs(SanctionReach.Chat, _mutedUntil);
        _chatClient.SanctionApplied += RecordEvent;

        _notificationClient.RaiseSanctionApplied(sanction);

        Assert.Same(sanction, _receivedEventArgs);
    }

    [Fact]
    public void SanctionApplied_Unsubscribed_IgnoresTheNotification()
    {
        _chatClient.SanctionApplied += RecordEvent;
        _chatClient.SanctionApplied -= RecordEvent;

        _notificationClient.RaiseSanctionApplied(new SanctionAppliedEventArgs(SanctionReach.Chat, _mutedUntil));

        Assert.Null(_receivedEventArgs);
    }

    private static LobbyChatLog CreateLog()
    {
        var message = new LobbyChatMessage
        {
            SenderNickname = SenderNickname,
            Text = MessageText,
            SentAt = _sentAt,
            IsOwn = true,
        };
        var log = new LobbyChatLog
        {
            Messages = [message],
            ConnectedPlayerCount = ConnectedPlayerCount,
            IsMuted = true,
            MutedUntil = _mutedUntil,
        };
        return log;
    }

    private static MatchChatMessageReceivedEventArgs CreateMatchMessage()
    {
        var message = new ChatMessage(new ChatAuthor(SenderNickname, isOwn: false), MessageText, _sentAt);
        return new MatchChatMessageReceivedEventArgs(MatchId, message);
    }

    private MatchCallSummary SummarizeMatchCall()
    {
        return (_service.ReceivedOperation, _service.ReceivedSessionToken, _service.ReceivedMatchId, _service.ReceivedText);
    }

    private void RecordEvent(object? sender, EventArgs e)
    {
        _receivedEventArgs = e;
    }
}
