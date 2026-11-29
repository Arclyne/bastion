using System;

namespace Bastion.Server.Application.Registrations;

public sealed class RegistrationRejectedException : Exception
{
    public RegistrationRejectedException(RegistrationRejection rejection)
        : base("The registration was rejected.")
    {
        ArgumentNullException.ThrowIfNull(rejection);

        Rejection = rejection;
    }

    public RegistrationRejection Rejection { get; }
}
