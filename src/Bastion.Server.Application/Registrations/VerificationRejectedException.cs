using System;

namespace Bastion.Server.Application.Registrations;

public sealed class VerificationRejectedException : Exception
{
    public VerificationRejectedException(VerificationRejection rejection)
        : base($"The email verification was turned down. Rejection={rejection}")
    {
        Rejection = rejection;
    }

    public VerificationRejection Rejection { get; }
}
