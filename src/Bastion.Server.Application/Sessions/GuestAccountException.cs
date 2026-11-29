using System;

namespace Bastion.Server.Application.Sessions;

public sealed class GuestAccountException : Exception
{
    private const string DefaultMessage = "The operation is only for registered players.";

    public GuestAccountException()
        : base(DefaultMessage)
    {
    }

    public GuestAccountException(string? message)
        : base(message)
    {
    }

    public GuestAccountException(string? message, Exception? innerException)
        : base(message, innerException)
    {
    }
}
