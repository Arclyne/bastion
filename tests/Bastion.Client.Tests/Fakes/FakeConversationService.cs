using System;
using Bastion.Contracts.Chat;
using Bastion.Contracts.PrivateChat;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeConversationService : IConversationService
{
    public FakeConversationService()
    {
        EntriesAnswer = [];
        LogAnswer = new PrivateConversationLog();
        ReceiptAnswer = new ChatMessageReceipt();
    }

    public ConversationEntry[] EntriesAnswer { get; set; }

    public PrivateConversationLog LogAnswer { get; set; }

    public ChatMessageReceipt ReceiptAnswer { get; set; }

    public Exception? Failure { get; set; }

    public string? ReceivedOperation { get; private set; }

    public string? ReceivedSessionToken { get; private set; }

    public string? ReceivedFriendCode { get; private set; }

    public string? ReceivedText { get; private set; }

    public ConversationEntry[] ListConversations(string? sessionToken)
    {
        Receive(nameof(ListConversations), sessionToken);
        return EntriesAnswer;
    }

    public PrivateConversationLog OpenConversation(string? sessionToken, string? friendCode)
    {
        ReceivedFriendCode = friendCode;
        Receive(nameof(OpenConversation), sessionToken);
        return LogAnswer;
    }

    public ChatMessageReceipt SendPrivateMessage(string? sessionToken, string? friendCode, string? text)
    {
        ReceivedFriendCode = friendCode;
        ReceivedText = text;
        Receive(nameof(SendPrivateMessage), sessionToken);
        return ReceiptAnswer;
    }

    public void MarkConversationRead(string? sessionToken, string? friendCode)
    {
        ReceivedFriendCode = friendCode;
        Receive(nameof(MarkConversationRead), sessionToken);
    }

    private void Receive(string operation, string? sessionToken)
    {
        ReceivedOperation = operation;
        ReceivedSessionToken = sessionToken;
        FakeFailure.ThrowIfSet(Failure);
    }
}
