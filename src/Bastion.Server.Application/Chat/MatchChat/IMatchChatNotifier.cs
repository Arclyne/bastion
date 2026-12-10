using System.Collections.Generic;

namespace Bastion.Server.Application.Chat.MatchChat;

public interface IMatchChatNotifier
{
    void NotifyMatchChatMessage(int matchId, IReadOnlyCollection<int> recipientAccountIds, PostedChatLine postedLine);
}
