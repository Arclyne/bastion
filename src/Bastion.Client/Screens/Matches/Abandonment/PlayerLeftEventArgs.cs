using System;
using Bastion.Client.Networking.Matches.Closure;

namespace Bastion.Client.Screens.Matches.Abandonment;

public sealed class PlayerLeftEventArgs : EventArgs
{
    public PlayerLeftEventArgs(string nickname, EndedMatchReason endReason)
    {
        ArgumentNullException.ThrowIfNull(nickname);

        Nickname = nickname;
        EndReason = endReason;
    }

    public string Nickname { get; }

    public EndedMatchReason EndReason { get; }
}
