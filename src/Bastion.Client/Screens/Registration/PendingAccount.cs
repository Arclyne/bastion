using System;
using Bastion.Client.Networking.Registrations;

namespace Bastion.Client.Screens.Registration;

public sealed class PendingAccount
{
    public PendingAccount(string identifier, VerificationCodeDelivery verificationCodeDelivery)
    {
        ArgumentNullException.ThrowIfNull(identifier);

        Identifier = identifier;
        VerificationCodeDelivery = verificationCodeDelivery;
    }

    public string Identifier { get; }

    public VerificationCodeDelivery VerificationCodeDelivery { get; }

    public bool IsReturning { get; init; }
}
