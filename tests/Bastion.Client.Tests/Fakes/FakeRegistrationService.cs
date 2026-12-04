using System;
using Bastion.Contracts.Accounts;
using Bastion.Contracts.Registrations;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeRegistrationService : IRegistrationService
{
    public VerificationCodeDelivery Delivery { get; set; }

    public Exception? Failure { get; set; }

    public ClientDevice? LastDevice { get; private set; }

    public string? LastCode { get; private set; }

    public VerificationCodeDelivery Register(RegistrationForm? form, ClientDevice? device)
    {
        LastDevice = device;
        ThrowFailure();
        return Delivery;
    }

    public void VerifyEmail(string? identifier, string? code, ClientDevice? device)
    {
        LastCode = code;
        LastDevice = device;
        ThrowFailure();
    }

    public VerificationCodeDelivery ResendVerificationCode(string? identifier, ClientDevice? device)
    {
        LastDevice = device;
        ThrowFailure();
        return Delivery;
    }

    private void ThrowFailure()
    {
        if (Failure is not null)
        {
            throw Failure;
        }
    }
}
