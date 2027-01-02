using System;
using System.Collections.Generic;
using Bastion.Client.Screens.MainMenu.Chat;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeFriendDirectory : IFriendDirectory
{
    private readonly Dictionary<string, PartnerPresence> _presences = [];

    public event EventHandler? FriendsChanged;

    public bool HasLoadFailed { get; private set; }

    public ConversationPresence GetPresence(string friendCode)
    {
        PartnerPresence presence = _presences.GetValueOrDefault(friendCode, PartnerPresence.NotFriend);
        return new ConversationPresence(presence, string.Empty);
    }

    public void ChangePresence(string friendCode, PartnerPresence presence)
    {
        _presences[friendCode] = presence;
        FriendsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void FailLoad()
    {
        HasLoadFailed = true;
        FriendsChanged?.Invoke(this, EventArgs.Empty);
    }
}
