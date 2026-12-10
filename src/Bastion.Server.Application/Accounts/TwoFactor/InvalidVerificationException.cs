using System;

namespace Bastion.Server.Application.Accounts.TwoFactor;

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
}
