using System;

namespace Bastion.Client.Screens.MainMenu.Profile;

public sealed class ProfileRequestedEventArgs : EventArgs
{
    public ProfileRequestedEventArgs(string nickname)
    {
        ArgumentNullException.ThrowIfNull(nickname);

        Nickname = nickname;
    }

    public string Nickname { get; }
}
