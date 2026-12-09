using System;
using System.Collections.Generic;
using System.ServiceModel;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Chat;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.PrivateChat;
using Bastion.Client.Tests.Fakes;
using Bastion.Contracts.Chat;
using Bastion.Contracts.PrivateChat;
using Xunit;
using CallSummary = (string? Operation, string? SessionToken, string? FriendCode);
using SendSummary = (string? SessionToken, string? FriendCode, string? Text);

namespace Bastion.Client.Tests.PrivateChat;

public sealed class TestConversationClient
{
    private const string SessionToken = "guest-session-token";
    private const string PartnerFriendCode = "MA3R7T";
    private const string MessageText = "hello";
    private const string PartnerNickname = "marta_muros";
    private const int UnreadCount = 3;
    private const ChatRejectionReason UnknownReason = (ChatRejectionReason)99;

    private static readonly DateTime _sentAt = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _mutedUntil = new(2026, 12, 9, 19, 0, 0, DateTimeKind.Utc);

    private readonly FakeConversationService _service = new();
    private readonly ConversationClient _conversationClient;

    public TestConversationClient()
    {
        var channel = new FakeServiceChannel<IConversationService>(_service);
        _conversationClient = new ConversationClient(channel);
    }

    public static TheoryData<ChatRejectionReason> RejectionReasons =>
        EnumTheoryData.ListAllValues<ChatRejectionReason>();

    [Theory]
    [MemberData(nameof(RejectionReasons))]
    public void SendMessage_RejectedFault_ThrowsSameRejection(ChatRejectionReason reason)
    {
        var fault = new ChatMessageRejectedFault { Reason = reason };
        _service.Failure = new FaultException<ChatMessageRejectedFault>(fault);
        Action sendMessage = () => _conversationClient.SendMessage(SessionToken, PartnerFriendCode, MessageText);

        Exception? exception = Record.Exception(sendMessage);

        var rejected = exception as ChatMessageRejectedException;
        Assert.Equal(reason.ToString(), rejected?.Rejection.ToString());
    }

    [Fact]
    public void SendMessage_UnknownRejectionReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new ChatMessageRejectedFault { Reason = UnknownReason };
        _service.Failure = new FaultException<ChatMessageRejectedFault>(fault);

        Action sendMessage = () => _conversationClient.SendMessage(SessionToken, PartnerFriendCode, MessageText);

        Assert.Throws<ArgumentOutOfRangeException>(sendMessage);
    }

    [Fact]
    public void ListConversations_ChannelForbiddenFault_ThrowsChatChannelForbiddenException()
    {
        _service.Failure = CreateChannelForbiddenFault();

        Action listConversations = () => _conversationClient.ListConversations(SessionToken);

        Assert.Throws<ChatChannelForbiddenException>(listConversations);
    }

    [Fact]
    public void OpenConversation_ChannelForbiddenFault_ThrowsChatChannelForbiddenException()
    {
        _service.Failure = CreateChannelForbiddenFault();

        Action openConversation = () => _conversationClient.OpenConversation(SessionToken, PartnerFriendCode);

        Assert.Throws<ChatChannelForbiddenException>(openConversation);
    }

    [Fact]
    public void SendMessage_ChannelForbiddenFault_ThrowsChatChannelForbiddenException()
    {
        _service.Failure = CreateChannelForbiddenFault();

        Action sendMessage = () => _conversationClient.SendMessage(SessionToken, PartnerFriendCode, MessageText);

        Assert.Throws<ChatChannelForbiddenException>(sendMessage);
    }

    [Fact]
    public void MarkConversationRead_ChannelForbiddenFault_ThrowsChatChannelForbiddenException()
    {
        _service.Failure = CreateChannelForbiddenFault();

        Action markConversationRead = () => _conversationClient.MarkConversationRead(SessionToken, PartnerFriendCode);

        Assert.Throws<ChatChannelForbiddenException>(markConversationRead);
    }

    private static FaultException<ChatChannelForbiddenFault> CreateChannelForbiddenFault()
    {
        var fault = new ChatChannelForbiddenFault();
        return new FaultException<ChatChannelForbiddenFault>(fault);
    }

    [Fact]
    public void ListConversations_NullSessionToken_ThrowsArgumentNullException()
    {
        Action listConversations = () => _conversationClient.ListConversations(null!);

        Assert.Throws<ArgumentNullException>("sessionToken", listConversations);
    }

    [Fact]
    public void ListConversations_AnyToken_SendsTheSessionToken()
    {
        _conversationClient.ListConversations(SessionToken);

        Assert.Equal(SessionToken, _service.ReceivedSessionToken);
    }

    [Fact]
    public void ListConversations_ServerEntry_KeepsThePreview()
    {
        var entry = new ConversationEntry
        {
            PartnerNickname = PartnerNickname,
            PartnerFriendCode = PartnerFriendCode,
            IsFriend = true,
            LastMessage = CreateChatMessage(),
            UnreadCount = UnreadCount,
        };
        _service.EntriesAnswer = [entry];
        var expectedPreview = new ConversationPreview(CreateExpectedContact(), CreateExpectedMessage(), UnreadCount);

        IReadOnlyList<ConversationPreview> previews = _conversationClient.ListConversations(SessionToken);

        Assert.Equal(expectedPreview, previews[0]);
    }

    [Fact]
    public void ListConversations_LostConnection_ThrowsConnectionLostException()
    {
        _service.Failure = new CommunicationException();

        Action listConversations = () => _conversationClient.ListConversations(SessionToken);

        Assert.Throws<ConnectionLostException>(listConversations);
    }

    [Fact]
    public void ListConversations_TimedOut_ThrowsConnectionLostException()
    {
        _service.Failure = new TimeoutException();

        Action listConversations = () => _conversationClient.ListConversations(SessionToken);

        Assert.Throws<ConnectionLostException>(listConversations);
    }

    [Fact]
    public void ListConversations_UntypedFault_ThrowsServerErrorException()
    {
        _service.Failure = new FaultException();

        Action listConversations = () => _conversationClient.ListConversations(SessionToken);

        Assert.Throws<ServerErrorException>(listConversations);
    }

    [Fact]
    public void OpenConversation_NullSessionToken_ThrowsArgumentNullException()
    {
        Action openConversation = () => _conversationClient.OpenConversation(null!, PartnerFriendCode);

        Assert.Throws<ArgumentNullException>("sessionToken", openConversation);
    }

    [Fact]
    public void OpenConversation_NullFriendCode_ThrowsArgumentNullException()
    {
        Action openConversation = () => _conversationClient.OpenConversation(SessionToken, null!);

        Assert.Throws<ArgumentNullException>("friendCode", openConversation);
    }

    [Fact]
    public void OpenConversation_AnyPartner_SendsTokenAndCode()
    {
        CallSummary expectedCall = (nameof(IConversationService.OpenConversation), SessionToken, PartnerFriendCode);

        _conversationClient.OpenConversation(SessionToken, PartnerFriendCode);

        Assert.Equal(expectedCall, SummarizeReceivedCall());
    }

    [Fact]
    public void OpenConversation_ServerLog_KeepsTheContact()
    {
        _service.LogAnswer = CreateLog();

        ConversationTranscript transcript = _conversationClient.OpenConversation(SessionToken, PartnerFriendCode);

        Assert.Equal(CreateExpectedContact(), transcript.Contact);
    }

    [Fact]
    public void OpenConversation_ServerLog_KeepsTheMessage()
    {
        _service.LogAnswer = CreateLog();

        ConversationTranscript transcript = _conversationClient.OpenConversation(SessionToken, PartnerFriendCode);

        Assert.Equal(CreateExpectedMessage(), transcript.Messages[0]);
    }

    [Fact]
    public void OpenConversation_MutedLog_KeepsMuteStatus()
    {
        _service.LogAnswer = CreateLog();

        ConversationTranscript transcript = _conversationClient.OpenConversation(SessionToken, PartnerFriendCode);

        Assert.Equal(new ChatMuteStatus(true, _mutedUntil), transcript.MuteStatus);
    }

    [Fact]
    public void OpenConversation_LogWithoutMessages_ReturnsNoMessages()
    {
        _service.LogAnswer = new PrivateConversationLog();

        ConversationTranscript transcript = _conversationClient.OpenConversation(SessionToken, PartnerFriendCode);

        Assert.Empty(transcript.Messages);
    }

    [Fact]
    public void SendMessage_NullSessionToken_ThrowsArgumentNullException()
    {
        Action sendMessage = () => _conversationClient.SendMessage(null!, PartnerFriendCode, MessageText);

        Assert.Throws<ArgumentNullException>("sessionToken", sendMessage);
    }

    [Fact]
    public void SendMessage_NullFriendCode_ThrowsArgumentNullException()
    {
        Action sendMessage = () => _conversationClient.SendMessage(SessionToken, null!, MessageText);

        Assert.Throws<ArgumentNullException>("friendCode", sendMessage);
    }

    [Fact]
    public void SendMessage_NullText_ThrowsArgumentNullException()
    {
        Action sendMessage = () => _conversationClient.SendMessage(SessionToken, PartnerFriendCode, null!);

        Assert.Throws<ArgumentNullException>("text", sendMessage);
    }

    [Fact]
    public void SendMessage_AnyText_SendsTokenCodeAndText()
    {
        SendSummary expectedCall = (SessionToken, PartnerFriendCode, MessageText);

        _conversationClient.SendMessage(SessionToken, PartnerFriendCode, MessageText);

        Assert.Equal(expectedCall, (_service.ReceivedSessionToken, _service.ReceivedFriendCode, _service.ReceivedText));
    }

    [Fact]
    public void SendMessage_ServerReceipt_ReturnsSentTime()
    {
        _service.ReceiptAnswer = new ChatMessageReceipt { SentAt = _sentAt };

        DateTime sentAt = _conversationClient.SendMessage(SessionToken, PartnerFriendCode, MessageText);

        Assert.Equal(_sentAt, sentAt);
    }

    [Fact]
    public void MarkConversationRead_NullSessionToken_ThrowsArgumentNullException()
    {
        Action markConversationRead = () => _conversationClient.MarkConversationRead(null!, PartnerFriendCode);

        Assert.Throws<ArgumentNullException>("sessionToken", markConversationRead);
    }

    [Fact]
    public void MarkConversationRead_NullFriendCode_ThrowsArgumentNullException()
    {
        Action markConversationRead = () => _conversationClient.MarkConversationRead(SessionToken, null!);

        Assert.Throws<ArgumentNullException>("friendCode", markConversationRead);
    }

    [Fact]
    public void MarkConversationRead_AnyPartner_SendsTokenAndCode()
    {
        CallSummary expectedCall = (nameof(IConversationService.MarkConversationRead), SessionToken, PartnerFriendCode);

        _conversationClient.MarkConversationRead(SessionToken, PartnerFriendCode);

        Assert.Equal(expectedCall, SummarizeReceivedCall());
    }

    private static PrivateChatMessage CreateChatMessage()
    {
        var message = new PrivateChatMessage
        {
            Text = MessageText,
            SentAt = _sentAt,
            IsOwn = true,
        };
        return message;
    }

    private static PrivateConversationLog CreateLog()
    {
        var log = new PrivateConversationLog
        {
            PartnerNickname = PartnerNickname,
            PartnerFriendCode = PartnerFriendCode,
            IsFriend = true,
            Messages = [CreateChatMessage()],
            IsMuted = true,
            MutedUntil = _mutedUntil,
        };
        return log;
    }

    private static ConversationContact CreateExpectedContact()
    {
        var partner = new PlayerTag(PartnerNickname, PartnerFriendCode);
        return new ConversationContact(partner, isFriend: true);
    }

    private static PrivateMessage CreateExpectedMessage()
    {
        return new PrivateMessage(MessageText, _sentAt, isOwn: true);
    }

    private CallSummary SummarizeReceivedCall()
    {
        return (_service.ReceivedOperation, _service.ReceivedSessionToken, _service.ReceivedFriendCode);
    }
}
