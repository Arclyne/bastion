using System;
using Bastion.Client.Networking.Chat;

namespace Bastion.Client.Networking.Notifications.Chat;

public sealed class ChatMessagePostedEventArgs : EventArgs
{
    public ChatMessagePostedEventArgs(ChatMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        Message = message;
    }

    public ChatMessage Message { get; }
}
