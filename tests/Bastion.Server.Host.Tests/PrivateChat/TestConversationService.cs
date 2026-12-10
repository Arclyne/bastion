using System;
using System.Linq;
using Bastion.Contracts.Chat;
using Bastion.Contracts.PrivateChat;
using Bastion.Contracts.Sessions;
using Bastion.Domain.Chat;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Chat;
using Bastion.Server.Application.PrivateChat;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.PrivateChat;
using Bastion.Server.Host.Tests.Fakes;
using CoreWCF;
using Microsoft.EntityFrameworkCore;
using Xunit;
using EntrySummary = (string? PartnerNickname, string? PartnerFriendCode, bool IsFriend, int UnreadCount, long? LastMessageId);
using MessageSummary = (long MessageId, string? Text, System.DateTime SentAt, bool IsOwn);

namespace Bastion.Server.Host.Tests.PrivateChat;

public sealed class TestConversationService
{
    private const string SessionToken = "open-session-token";
    private const string FriendCode = "MRT4KQ";
    private const string OtherFriendCode = "PDR7ZX";
    private const string FriendNickname = "marta_muros";
    private const string OtherNickname = "pedro_rocas";
    private const string Text = "Rematch tonight?";
    private const string ReplyText = "Sure, at nine.";
    private const int OwnAccountId = 7;
    private const int FriendAccountId = 9;
    private const int OtherAccountId = 11;
    private const long OwnMessageId = 601;
    private const long ReplyMessageId = 602;
    private const int UnreadCount = 3;
    private const int NoUnreadMessages = 0;
    private const int OneCall = 1;

    private static readonly DateTime _now = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _ownSentAt = new(2026, 12, 9, 17, 58, 0, DateTimeKind.Utc);
    private static readonly DateTime _replySentAt = new(2026, 12, 9, 17, 59, 0, DateTimeKind.Utc);
    private static readonly DateTime _storedSentAt = new(2026, 12, 9, 17, 59, 0, DateTimeKind.Unspecified);
    private static readonly DateTime _muteEnd = new(2026, 12, 10, 18, 0, 0, DateTimeKind.Utc);
    private static readonly MessageRoute _ownRoute = new(OwnAccountId, FriendAccountId);
    private static readonly MessageRoute _replyRoute = new(FriendAccountId, OwnAccountId);
    private static readonly ConversationPartner _friend = new(
        new PlayerIdentity(FriendAccountId, FriendNickname, FriendCode),
        isFriend: true);

    private static readonly ConversationPartner _stranger = new(
        new PlayerIdentity(OtherAccountId, OtherNickname, OtherFriendCode),
        isFriend: false);

    private static readonly Message _ownMessage = FakeMessages.CreateStoredPrivate(
        OwnMessageId,
        _ownRoute,
        Text,
        _ownSentAt);

    private static readonly Message _replyMessage = FakeMessages.CreateStoredPrivate(
        ReplyMessageId,
        _replyRoute,
        ReplyText,
        _replySentAt);

    private readonly FakePrivateChatService _privateChatService = new();
    private readonly ConversationService _conversationService;

    public TestConversationService()
    {
        var clock = new FixedTimeProvider(_now);
        _conversationService = new ConversationService(_privateChatService, clock);
    }

    [Fact]
    public void ListConversations_SessionToken_AsksWithSameTokenAndClockTime()
    {
        _conversationService.ListConversations(SessionToken);

        Assert.Equal((SessionToken, _now), SummarizeTokenRequest());
    }

    [Fact]
    public void ListConversations_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action listConversations = () => _conversationService.ListConversations(null);

        Assert.Throws<FaultException<InvalidSessionFault>>(listConversations);
    }

    [Fact]
    public void ListConversations_InvalidSession_ThrowsInvalidSessionFault()
    {
        _privateChatService.Failure = new InvalidSessionException();

        Action listConversations = () => _conversationService.ListConversations(SessionToken);

        Assert.Throws<FaultException<InvalidSessionFault>>(listConversations);
    }

    [Fact]
    public void ListConversations_GuestAccount_ThrowsChannelForbiddenFault()
    {
        _privateChatService.Failure = new GuestAccountException();

        Action listConversations = () => _conversationService.ListConversations(SessionToken);

        Assert.Throws<FaultException<ChatChannelForbiddenFault>>(listConversations);
    }

    [Fact]
    public void ListConversations_DatabaseFailure_ThrowsUntypedFault()
    {
        _privateChatService.Failure = new FakeDbException();

        Action listConversations = () => _conversationService.ListConversations(SessionToken);

        Assert.Throws<FaultException>(listConversations);
    }

    [Fact]
    public void ListConversations_DatabaseFailure_KeepsDatabaseMessageOut()
    {
        _privateChatService.Failure = new FakeDbException();
        Action listConversations = () => _conversationService.ListConversations(SessionToken);

        Exception? exception = Record.Exception(listConversations);

        Assert.DoesNotContain(FakeDbException.UnreachableDatabaseMessage, exception?.Message);
    }

    [Fact]
    public void ListConversations_Summaries_ReturnsSameEntriesInOrder()
    {
        _privateChatService.ConversationsAnswer =
        [
            new ConversationSummary(_friend, new PrivateMessageEntry(_replyMessage, isOwn: false), UnreadCount),
            new ConversationSummary(_stranger, new PrivateMessageEntry(_ownMessage, isOwn: true), NoUnreadMessages),
        ];
        EntrySummary[] expectedEntries =
        [
            (FriendNickname, FriendCode, true, UnreadCount, ReplyMessageId),
            (OtherNickname, OtherFriendCode, false, NoUnreadMessages, OwnMessageId),
        ];

        ConversationEntry[] entries = _conversationService.ListConversations(SessionToken);

        Assert.Equal(expectedEntries, SummarizeEntries(entries));
    }

    [Fact]
    public void ListConversations_LastMessage_ReturnsSameMessage()
    {
        var lastMessage = new PrivateMessageEntry(_replyMessage, isOwn: false);
        _privateChatService.ConversationsAnswer = [new ConversationSummary(_friend, lastMessage, UnreadCount)];
        var expectedMessage = new MessageSummary(ReplyMessageId, ReplyText, _replySentAt, false);

        ConversationEntry[] entries = _conversationService.ListConversations(SessionToken);

        PrivateChatMessage returnedMessage = entries.Single().LastMessage ?? new PrivateChatMessage();
        Assert.Equal(expectedMessage, SummarizeMessage(returnedMessage));
    }

    [Fact]
    public void OpenConversation_FriendCode_OpensWithSameTokenCodeAndClockTime()
    {
        _conversationService.OpenConversation(SessionToken, FriendCode);

        Assert.Equal((SessionToken, FriendCode, _now, OneCall), SummarizeCodeRequest(_privateChatService.OpenCallCount));
    }

    [Fact]
    public void OpenConversation_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action openConversation = () => _conversationService.OpenConversation(null, FriendCode);

        Assert.Throws<FaultException<InvalidSessionFault>>(openConversation);
    }

    [Fact]
    public void OpenConversation_NullFriendCode_ThrowsPlayerNotFoundRejection()
    {
        Action openConversation = () => _conversationService.OpenConversation(SessionToken, null);

        Assert.Equal(ChatRejectionReason.PlayerNotFound, RecordRejectionReason(openConversation));
    }

    [Fact]
    public void OpenConversation_InvalidSession_ThrowsInvalidSessionFault()
    {
        _privateChatService.Failure = new InvalidSessionException();

        Action openConversation = () => _conversationService.OpenConversation(SessionToken, FriendCode);

        Assert.Throws<FaultException<InvalidSessionFault>>(openConversation);
    }

    [Fact]
    public void OpenConversation_GuestAccount_ThrowsChannelForbiddenFault()
    {
        _privateChatService.Failure = new GuestAccountException();

        Action openConversation = () => _conversationService.OpenConversation(SessionToken, FriendCode);

        Assert.Throws<FaultException<ChatChannelForbiddenFault>>(openConversation);
    }

    [Fact]
    public void OpenConversation_UnknownCode_ThrowsPlayerNotFoundRejection()
    {
        _privateChatService.Failure = new ChatMessageRejectedException(ChatRejection.PlayerNotFound);

        Action openConversation = () => _conversationService.OpenConversation(SessionToken, FriendCode);

        Assert.Equal(ChatRejectionReason.PlayerNotFound, RecordRejectionReason(openConversation));
    }

    [Fact]
    public void OpenConversation_DatabaseFailure_ThrowsUntypedFault()
    {
        _privateChatService.Failure = new FakeDbException();

        Action openConversation = () => _conversationService.OpenConversation(SessionToken, FriendCode);

        Assert.Throws<FaultException>(openConversation);
    }

    [Fact]
    public void OpenConversation_MutedConversation_ReturnsSamePartnerAndMute()
    {
        var muteStatus = new ChatMuteStatus(IsMuted: true, EndsAt: _muteEnd);
        _privateChatService.ConversationAnswer = new PrivateConversation(_friend, [], muteStatus);

        PrivateConversationLog log = _conversationService.OpenConversation(SessionToken, FriendCode);

        Assert.Equal((FriendNickname, FriendCode, true, true, _muteEnd), SummarizeConversation(log));
    }

    [Fact]
    public void OpenConversation_Messages_ReturnsSameMessagesInOrder()
    {
        PrivateMessageEntry[] messages =
        [
            new(_ownMessage, isOwn: true),
            new(_replyMessage, isOwn: false),
        ];
        _privateChatService.ConversationAnswer = new PrivateConversation(_friend, messages, ChatMuteStatus.None);
        MessageSummary[] expectedMessages =
        [
            (OwnMessageId, Text, _ownSentAt, true),
            (ReplyMessageId, ReplyText, _replySentAt, false),
        ];

        PrivateConversationLog log = _conversationService.OpenConversation(SessionToken, FriendCode);

        Assert.Equal(expectedMessages, SummarizeMessages(log));
    }

    [Fact]
    public void OpenConversation_StoredSendTime_ReturnsItAsUtc()
    {
        Message storedMessage = FakeMessages.CreateStoredPrivate(ReplyMessageId, _replyRoute, ReplyText, _storedSentAt);
        PrivateMessageEntry[] messages = [new(storedMessage, isOwn: false)];
        _privateChatService.ConversationAnswer = new PrivateConversation(_friend, messages, ChatMuteStatus.None);

        PrivateConversationLog log = _conversationService.OpenConversation(SessionToken, FriendCode);

        Assert.Equal(DateTimeKind.Utc, log.Messages?.Single().SentAt.Kind);
    }

    [Fact]
    public void SendPrivateMessage_Text_AsksWithSameTokenDraftAndClockTime()
    {
        var expectedDraft = new PrivateMessageDraft(FriendCode, Text);

        _conversationService.SendPrivateMessage(SessionToken, FriendCode, Text);

        Assert.Equal((SessionToken, expectedDraft, _now), SummarizeDraftRequest());
    }

    [Fact]
    public void SendPrivateMessage_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action sendPrivateMessage = () => _conversationService.SendPrivateMessage(null, FriendCode, Text);

        Assert.Throws<FaultException<InvalidSessionFault>>(sendPrivateMessage);
    }

    [Fact]
    public void SendPrivateMessage_NullFriendCode_ThrowsPlayerNotFoundRejection()
    {
        Action sendPrivateMessage = () => _conversationService.SendPrivateMessage(SessionToken, null, Text);

        Assert.Equal(ChatRejectionReason.PlayerNotFound, RecordRejectionReason(sendPrivateMessage));
    }

    [Fact]
    public void SendPrivateMessage_NullText_ThrowsInvalidMessageRejection()
    {
        Action sendPrivateMessage = () => _conversationService.SendPrivateMessage(SessionToken, FriendCode, null);

        Assert.Equal(ChatRejectionReason.InvalidMessage, RecordRejectionReason(sendPrivateMessage));
    }

    [Fact]
    public void SendPrivateMessage_InvalidSession_ThrowsInvalidSessionFault()
    {
        _privateChatService.Failure = new InvalidSessionException();

        Action sendPrivateMessage = () => _conversationService.SendPrivateMessage(SessionToken, FriendCode, Text);

        Assert.Throws<FaultException<InvalidSessionFault>>(sendPrivateMessage);
    }

    [Fact]
    public void SendPrivateMessage_GuestAccount_ThrowsChannelForbiddenFault()
    {
        _privateChatService.Failure = new GuestAccountException();

        Action sendPrivateMessage = () => _conversationService.SendPrivateMessage(SessionToken, FriendCode, Text);

        Assert.Throws<FaultException<ChatChannelForbiddenFault>>(sendPrivateMessage);
    }

    [Fact]
    public void SendPrivateMessage_NotFriends_ThrowsNotFriendsRejection()
    {
        _privateChatService.Failure = new ChatMessageRejectedException(ChatRejection.NotFriends);

        Action sendPrivateMessage = () => _conversationService.SendPrivateMessage(SessionToken, FriendCode, Text);

        Assert.Equal(ChatRejectionReason.NotFriends, RecordRejectionReason(sendPrivateMessage));
    }

    [Fact]
    public void SendPrivateMessage_SaveFailure_ThrowsUntypedFault()
    {
        _privateChatService.Failure = new DbUpdateException();

        Action sendPrivateMessage = () => _conversationService.SendPrivateMessage(SessionToken, FriendCode, Text);

        Assert.Throws<FaultException>(sendPrivateMessage);
    }

    [Fact]
    public void SendPrivateMessage_DatabaseFailure_ThrowsUntypedFault()
    {
        _privateChatService.Failure = new FakeDbException();

        Action sendPrivateMessage = () => _conversationService.SendPrivateMessage(SessionToken, FriendCode, Text);

        Assert.Throws<FaultException>(sendPrivateMessage);
    }

    [Fact]
    public void SendPrivateMessage_SavedMessage_ReturnsSameIdAndSendTime()
    {
        _privateChatService.MessageAnswer = _ownMessage;

        ChatMessageReceipt receipt = _conversationService.SendPrivateMessage(SessionToken, FriendCode, Text);

        Assert.Equal((OwnMessageId, _ownSentAt), (receipt.MessageId, receipt.SentAt));
    }

    [Fact]
    public void MarkConversationRead_FriendCode_MarksWithSameTokenCodeAndClockTime()
    {
        _conversationService.MarkConversationRead(SessionToken, FriendCode);

        Assert.Equal((SessionToken, FriendCode, _now, OneCall), SummarizeCodeRequest(_privateChatService.MarkReadCallCount));
    }

    [Fact]
    public void MarkConversationRead_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action markRead = () => _conversationService.MarkConversationRead(null, FriendCode);

        Assert.Throws<FaultException<InvalidSessionFault>>(markRead);
    }

    [Fact]
    public void MarkConversationRead_NullFriendCode_ThrowsPlayerNotFoundRejection()
    {
        Action markRead = () => _conversationService.MarkConversationRead(SessionToken, null);

        Assert.Equal(ChatRejectionReason.PlayerNotFound, RecordRejectionReason(markRead));
    }

    [Fact]
    public void MarkConversationRead_InvalidSession_ThrowsInvalidSessionFault()
    {
        _privateChatService.Failure = new InvalidSessionException();

        Action markRead = () => _conversationService.MarkConversationRead(SessionToken, FriendCode);

        Assert.Throws<FaultException<InvalidSessionFault>>(markRead);
    }

    [Fact]
    public void MarkConversationRead_GuestAccount_ThrowsChannelForbiddenFault()
    {
        _privateChatService.Failure = new GuestAccountException();

        Action markRead = () => _conversationService.MarkConversationRead(SessionToken, FriendCode);

        Assert.Throws<FaultException<ChatChannelForbiddenFault>>(markRead);
    }

    [Fact]
    public void MarkConversationRead_UnknownCode_ThrowsPlayerNotFoundRejection()
    {
        _privateChatService.Failure = new ChatMessageRejectedException(ChatRejection.PlayerNotFound);

        Action markRead = () => _conversationService.MarkConversationRead(SessionToken, FriendCode);

        Assert.Equal(ChatRejectionReason.PlayerNotFound, RecordRejectionReason(markRead));
    }

    [Fact]
    public void MarkConversationRead_SaveFailure_ThrowsUntypedFault()
    {
        _privateChatService.Failure = new DbUpdateException();

        Action markRead = () => _conversationService.MarkConversationRead(SessionToken, FriendCode);

        Assert.Throws<FaultException>(markRead);
    }

    [Fact]
    public void MarkConversationRead_DatabaseFailure_ThrowsUntypedFault()
    {
        _privateChatService.Failure = new FakeDbException();

        Action markRead = () => _conversationService.MarkConversationRead(SessionToken, FriendCode);

        Assert.Throws<FaultException>(markRead);
    }

    private static ChatRejectionReason? RecordRejectionReason(Action operation)
    {
        Exception? exception = Record.Exception(operation);
        var rejection = exception as FaultException<ChatMessageRejectedFault>;
        return rejection?.Detail.Reason;
    }

    private static EntrySummary[] SummarizeEntries(ConversationEntry[] entries)
    {
        return
        [
            .. entries
                .Select(entry => (entry.PartnerNickname, entry.PartnerFriendCode, entry.IsFriend, entry.UnreadCount, entry.LastMessage?.MessageId)),
        ];
    }

    private static MessageSummary SummarizeMessage(PrivateChatMessage message)
    {
        return (message.MessageId, message.Text, message.SentAt, message.IsOwn);
    }

    private static MessageSummary[] SummarizeMessages(PrivateConversationLog log)
    {
        PrivateChatMessage[] messages = log.Messages ?? [];
        return
        [
            .. messages
                .Select(SummarizeMessage),
        ];
    }

    private static (string?, string?, bool, bool, DateTime?) SummarizeConversation(PrivateConversationLog log)
    {
        return (log.PartnerNickname, log.PartnerFriendCode, log.IsFriend, log.IsMuted, log.MutedUntil);
    }

    private (string, DateTime) SummarizeTokenRequest()
    {
        return (_privateChatService.ReceivedSessionToken, _privateChatService.ReceivedNow);
    }

    private (string, string, DateTime, int) SummarizeCodeRequest(int callCount)
    {
        return (_privateChatService.ReceivedSessionToken, _privateChatService.ReceivedFriendCode, _privateChatService.ReceivedNow, callCount);
    }

    private (string, PrivateMessageDraft, DateTime) SummarizeDraftRequest()
    {
        return (_privateChatService.ReceivedSessionToken, _privateChatService.ReceivedDraft, _privateChatService.ReceivedNow);
    }
}
