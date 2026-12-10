using System;

namespace Bastion.Client.Networking.Accounts.Login;

public sealed class InvalidCredentialsException : Exception
{
    private const string DefaultMessage = "The identifier or the password is not valid.";

    public InvalidCredentialsException()
        : base(DefaultMessage)
    {
    }

    public InvalidCredentialsException(string? message)
        : base(message)
    {
    }

    public InvalidCredentialsException(string? message, Exception? innerException)
        : base(message, innerException)
    {
    }

    public InvalidCredentialsException(Exception innerException)
        : base(DefaultMessage, innerException)
    {
        ArgumentNullException.ThrowIfNull(innerException);
    }
}
