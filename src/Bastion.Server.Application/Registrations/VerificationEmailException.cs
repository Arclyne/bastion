using System;

namespace Bastion.Server.Application.Registrations;

public sealed class VerificationEmailException : Exception
{
    private const string DefaultMessage = "The verification email could not be delivered.";

    public VerificationEmailException()
        : base(DefaultMessage)
    {
    }

    public VerificationEmailException(string? message)
        : base(message)
    {
    }

    public VerificationEmailException(string? message, Exception? innerException)
        : base(message, innerException)
    {
    }
}
