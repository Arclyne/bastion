using System;
using Bastion.Contracts.Accounts;
using Bastion.Contracts.Registrations;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeRegistrationService : IRegistrationService
{
    public VerificationCodeDelivery DeliveryAnswer { get; set; }

    public Exception? Failure { get; set; }

    public RegistrationForm? ReceivedForm { get; private set; }

    public string? ReceivedIdentifier { get; private set; }

    public string? ReceivedCode { get; private set; }

    public ClientDevice? ReceivedDevice { get; private set; }

    public VerificationCodeDelivery Register(RegistrationForm? form, ClientDevice? device)
    {
        ReceivedForm = form;
        Receive(device);
        return DeliveryAnswer;
    }

    public void VerifyEmail(string? identifier, string? code, ClientDevice? device)
    {
        ReceivedIdentifier = identifier;
        ReceivedCode = code;
        Receive(device);
    }

    public VerificationCodeDelivery ResendVerificationCode(string? identifier, ClientDevice? device)
    {
        ReceivedIdentifier = identifier;
        Receive(device);
        return DeliveryAnswer;
    }

    private void Receive(ClientDevice? device)
    {
        ReceivedDevice = device;
        FakeFailure.ThrowIfSet(Failure);
    }
}
