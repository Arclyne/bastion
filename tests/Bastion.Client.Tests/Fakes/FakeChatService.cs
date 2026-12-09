using System;
using Bastion.Contracts.Chat;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeChatService : IChatService
{
    public FakeChatService()
    {
        ReceiptAnswer = new ChatMessageReceipt();
        LogAnswer = new LobbyChatLog();
    }

    public ChatMessageReceipt ReceiptAnswer { get; set; }

    public LobbyChatLog LogAnswer { get; set; }

    public Exception? Failure { get; set; }

    public string? ReceivedOperation { get; private set; }

    public string? ReceivedSessionToken { get; private set; }

    public string? ReceivedText { get; private set; }

    public int ReceivedMatchId { get; private set; }

    public ChatMessageReceipt SendChatMessage(string? sessionToken, string? text)
    {
        ReceivedText = text;
        Receive(nameof(SendChatMessage), sessionToken);
        return ReceiptAnswer;
    }

    public LobbyChatLog OpenLobbyChat(string? sessionToken)
    {
        Receive(nameof(OpenLobbyChat), sessionToken);
        return LogAnswer;
    }

    public ChatMessageReceipt SendMatchChatMessage(string? sessionToken, int matchId, string? text)
    {
        ReceivedMatchId = matchId;
        ReceivedText = text;
        Receive(nameof(SendMatchChatMessage), sessionToken);
        return ReceiptAnswer;
    }

    private void Receive(string operation, string? sessionToken)
    {
        ReceivedOperation = operation;
        ReceivedSessionToken = sessionToken;
        FakeFailure.ThrowIfSet(Failure);
    }
}
