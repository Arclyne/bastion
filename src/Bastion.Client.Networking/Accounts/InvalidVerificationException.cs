using System;

namespace Bastion.Client.Networking.Accounts;

public sealed class InvalidVerificationException : Exception
{
    private const string DefaultMessage = "The verification is not valid.";

    public InvalidVerificationException()
        : base(DefaultMessage)
    {
    }

    public InvalidVerificationException(string? message)
        : base(message)
    {
    }

    public InvalidVerificationException(string? message, Exception? innerException)
        : base(message, innerException)
    {
    }

    public InvalidVerificationException(Exception innerException)
        : base(DefaultMessage, innerException)
    {
        ArgumentNullException.ThrowIfNull(innerException);
    }
}
