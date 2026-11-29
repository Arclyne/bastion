using System;

namespace Bastion.Server.Application.Common;

public sealed class ConcurrentChangeException : Exception
{
    private const string DefaultMessage = "Another request changed the same data first.";

    public ConcurrentChangeException()
        : base(DefaultMessage)
    {
    }

    public ConcurrentChangeException(string? message)
        : base(message)
    {
    }

    public ConcurrentChangeException(string? message, Exception? innerException)
        : base(message, innerException)
    {
    }
}
