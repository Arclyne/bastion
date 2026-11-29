using System;

namespace Bastion.Client.Networking.Registrations;

public sealed class EmailVerificationRejectedException : Exception
{
    public EmailVerificationRejectedException(EmailVerificationRejection rejection, Exception innerException)
        : base($"The server turned down the email verification. Rejection={rejection}", innerException)
    {
        ArgumentNullException.ThrowIfNull(innerException);

        Rejection = rejection;
    }

    public EmailVerificationRejection Rejection { get; }
}
