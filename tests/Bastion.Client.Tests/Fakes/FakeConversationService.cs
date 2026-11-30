using System;
using Bastion.Contracts.Chat;
using Bastion.Contracts.PrivateChat;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeConversationService : IConversationService
{
    public Exception? Failure { get; set; }

    public ConversationEntry[] ListConversations(string? sessionToken)
    {
        ThrowFailure();
        return [];
    }

    public PrivateConversationLog OpenConversation(string? sessionToken, string? friendCode)
    {
        ThrowFailure();
        return new PrivateConversationLog();
    }

    public ChatMessageReceipt SendPrivateMessage(string? sessionToken, string? friendCode, string? text)
    {
        ThrowFailure();
        return new ChatMessageReceipt();
    }

    public void MarkConversationRead(string? sessionToken, string? friendCode)
    {
        ThrowFailure();
    }

    private void ThrowFailure()
    {
        if (Failure is not null)
        {
            throw Failure;
        }
    }
}
