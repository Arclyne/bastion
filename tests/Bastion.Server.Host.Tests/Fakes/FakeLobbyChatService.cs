using System;
using Bastion.Server.Application.Chat;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeLobbyChatService : ILobbyChatService
{
    private const int NoConnectedPlayers = 0;

    public PostedChatLine PostedLineAnswer { get; set; } = FakeChatLines.NoPostedLine;

    public LobbyChatHistory HistoryAnswer { get; set; } = new([], NoConnectedPlayers, ChatMuteStatus.None);

    public Exception? Failure { get; set; }

    public string ReceivedSessionToken { get; private set; } = string.Empty;

    public string ReceivedText { get; private set; } = string.Empty;

    public DateTime ReceivedNow { get; private set; }

    public PostedChatLine SendMessage(string sessionToken, string text, DateTime now)
    {
        ReceivedSessionToken = sessionToken;
        ReceivedText = text;
        ReceivedNow = now;
        FakeFailure.ThrowIfSet(Failure);
        return PostedLineAnswer;
    }

    public LobbyChatHistory OpenLobbyChat(string sessionToken, DateTime now)
    {
        ReceivedSessionToken = sessionToken;
        ReceivedNow = now;
        FakeFailure.ThrowIfSet(Failure);
        return HistoryAnswer;
    }
}
