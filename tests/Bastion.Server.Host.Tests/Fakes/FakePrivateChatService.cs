using System;
using System.Collections.Generic;
using Bastion.Domain.Chat;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Chat;
using Bastion.Server.Application.PrivateChat;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakePrivateChatService : IPrivateChatService
{
    private const int NoAccountId = 0;
    private const int AuthorId = 1;
    private const int RecipientId = 2;
    private const long NoMessageId = 0;

    private static readonly PlayerIdentity _noPlayer = new(NoAccountId, string.Empty, string.Empty);

    public IReadOnlyList<ConversationSummary> ConversationsAnswer { get; set; } = [];

    public PrivateConversation ConversationAnswer { get; set; } = new(
        new ConversationPartner(_noPlayer, isFriend: false),
        [],
        ChatMuteStatus.None);

    public Message MessageAnswer { get; set; } = FakeMessages.CreateStoredPrivate(
        NoMessageId,
        new MessageRoute(AuthorId, RecipientId),
        string.Empty,
        DateTime.MinValue);

    public Exception? Failure { get; set; }

    public string ReceivedSessionToken { get; private set; } = string.Empty;

    public string ReceivedFriendCode { get; private set; } = string.Empty;

    public PrivateMessageDraft ReceivedDraft { get; private set; } = new(string.Empty, string.Empty);

    public DateTime ReceivedNow { get; private set; }

    public int OpenCallCount { get; private set; }

    public int MarkReadCallCount { get; private set; }

    public IReadOnlyList<ConversationSummary> ListConversations(string sessionToken, DateTime now)
    {
        RecordRequest(sessionToken, now);
        return ConversationsAnswer;
    }

    public PrivateConversation OpenConversation(string sessionToken, string friendCode, DateTime now)
    {
        OpenCallCount++;
        ReceivedFriendCode = friendCode;
        RecordRequest(sessionToken, now);
        return ConversationAnswer;
    }

    public Message SendPrivateMessage(string sessionToken, PrivateMessageDraft draft, DateTime now)
    {
        ReceivedDraft = draft;
        RecordRequest(sessionToken, now);
        return MessageAnswer;
    }

    public void MarkConversationRead(string sessionToken, string friendCode, DateTime now)
    {
        MarkReadCallCount++;
        ReceivedFriendCode = friendCode;
        RecordRequest(sessionToken, now);
    }

    private void RecordRequest(string sessionToken, DateTime now)
    {
        ReceivedSessionToken = sessionToken;
        ReceivedNow = now;
        FakeFailure.ThrowIfSet(Failure);
    }
}
