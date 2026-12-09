using System;
using Bastion.Contracts.Chat;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeChatService : IChatService
{
    public Exception? Failure { get; set; }

    public ChatMessageReceipt SendChatMessage(string? sessionToken, string? text)
    {
        ThrowFailureIfSet();
        return new ChatMessageReceipt();
    }

    public LobbyChatLog OpenLobbyChat(string? sessionToken)
    {
        ThrowFailureIfSet();
        return new LobbyChatLog();
    }

    public ChatMessageReceipt SendMatchChatMessage(string? sessionToken, int matchId, string? text)
    {
        ThrowFailureIfSet();
        return new ChatMessageReceipt();
    }

    private void ThrowFailureIfSet()
    {
        if (Failure is not null)
        {
            throw Failure;
        }
    }
}
