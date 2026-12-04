using System;

namespace Bastion.Server.Application.Accounts;

public sealed class AuthenticatorCodeRejectedException : Exception
{
    private const int NoAttemptsLeft = 0;

    public AuthenticatorCodeRejectedException(AuthenticatorCodeRejection rejection)
        : this(rejection, NoAttemptsLeft)
    {
    }

    public AuthenticatorCodeRejectedException(AuthenticatorCodeRejection rejection, int remainingAttempts)
        : base($"The authenticator code was not accepted. Rejection={rejection}")
    {
        Rejection = rejection;
        RemainingAttempts = remainingAttempts;
    }

    public AuthenticatorCodeRejection Rejection { get; }

    public int RemainingAttempts { get; }
}
