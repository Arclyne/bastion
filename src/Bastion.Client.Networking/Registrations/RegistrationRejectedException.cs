using System;

namespace Bastion.Client.Networking.Registrations;

public sealed class RegistrationRejectedException : Exception
{
    public RegistrationRejectedException(RegistrationRejection rejection, Exception innerException)
        : base("The server turned down the registration.", innerException)
    {
        ArgumentNullException.ThrowIfNull(rejection);
        ArgumentNullException.ThrowIfNull(innerException);

        Rejection = rejection;
    }

    public RegistrationRejection Rejection { get; }
}
