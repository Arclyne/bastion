using System;

namespace Bastion.Client.Screens.MainMenu.Chat;

public interface IFriendDirectory
{
    event EventHandler? FriendsChanged;

    bool HasLoadFailed { get; }

    ConversationPresence GetPresence(string friendCode);
}
