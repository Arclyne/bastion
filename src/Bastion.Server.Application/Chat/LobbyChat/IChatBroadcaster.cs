namespace Bastion.Server.Application.Chat.LobbyChat;

public interface IChatBroadcaster
{
    void Broadcast(PostedChatLine postedLine);

    int CountListeners();
}
