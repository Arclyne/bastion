using System;

namespace Bastion.Client.Networking.Accounts.Login;

public sealed class LoginCodeRejectedException : Exception
{
    public LoginCodeRejectedException(LoginCodeRejection rejection, int remainingAttempts, Exception innerException)
        : base($"The login code was not accepted. Rejection={rejection}", innerException)
    {
        ArgumentNullException.ThrowIfNull(innerException);

        Rejection = rejection;
        RemainingAttempts = remainingAttempts;
    }

    public LoginCodeRejection Rejection { get; }

    public int RemainingAttempts { get; }
}
