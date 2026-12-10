using System.Collections.Generic;

namespace Bastion.Server.Application.Chat.LobbyChat;

public interface ILobbyChatRoom
{
    PostedChatLine Post(ChatLine line);

    IReadOnlyList<PostedChatLine> ListRecent();

    int CountListeners();
}
