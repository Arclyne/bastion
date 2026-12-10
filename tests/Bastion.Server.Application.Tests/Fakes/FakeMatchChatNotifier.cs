using System.Collections.Generic;
using Bastion.Server.Application.Chat;
using Bastion.Server.Application.Chat.MatchChat;

namespace Bastion.Server.Application.Tests.Fakes;

public sealed class FakeMatchChatNotifier : IMatchChatNotifier
{
    public FakeMatchChatNotifier()
    {
        NotifiedMessages = [];
    }

    public List<NotifiedMatchChatMessage> NotifiedMessages { get; }

    public void NotifyMatchChatMessage(
        int matchId,
        IReadOnlyCollection<int> recipientAccountIds,
        PostedChatLine postedLine)
    {
        var notifiedMessage = new NotifiedMatchChatMessage(recipientAccountIds, postedLine);
        NotifiedMessages.Add(notifiedMessage);
    }
}
