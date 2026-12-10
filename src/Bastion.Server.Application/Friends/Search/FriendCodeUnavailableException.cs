using System;

namespace Bastion.Server.Application.Friends.Search;

public sealed class FriendCodeUnavailableException : Exception
{
    private const string DefaultMessage = "No free friend code was found.";

    public FriendCodeUnavailableException()
        : base(DefaultMessage)
    {
    }

    public FriendCodeUnavailableException(string? message)
        : base(message)
    {
    }

    public FriendCodeUnavailableException(string? message, Exception? innerException)
        : base(message, innerException)
    {
    }
}
