using System.Collections.Generic;
using Bastion.Server.Application.Chat;
using Bastion.Server.Application.Chat.LobbyChat;

namespace Bastion.Server.Application.Tests.Fakes;

public sealed class FakeChatBroadcaster : IChatBroadcaster
{
    public FakeChatBroadcaster()
    {
        Lines = [];
    }

    public List<PostedChatLine> Lines { get; }

    public int ListenerCount { get; set; }

    public void Broadcast(PostedChatLine postedLine)
    {
        Lines.Add(postedLine);
    }

    public int CountListeners()
    {
        return ListenerCount;
    }
}
