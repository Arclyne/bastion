using System;
using Bastion.Client.Networking.Chat;

namespace Bastion.Client.Networking.Notifications.Chat;

public sealed class MatchChatMessagePostedEventArgs : EventArgs
{
    public MatchChatMessagePostedEventArgs(int matchId, ChatMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        MatchId = matchId;
        Message = message;
    }

    public int MatchId { get; }

    public ChatMessage Message { get; }
}
