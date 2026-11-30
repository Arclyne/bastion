using System;
using Bastion.Contracts.Accounts;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeAccountService : IAccountService
{
    public FakeAccountService()
    {
        Session = new PlayerSession();
    }

    public PlayerSession Session { get; set; }

    public Exception? Failure { get; set; }

    public ClientDevice? LastDevice { get; private set; }

    public PlayerSession LogIn(PlayerCredentials? credentials, ClientDevice? device)
    {
        return Answer(device);
    }

    public PlayerSession CompleteLogIn(AuthenticatorAnswer? answer, ClientDevice? device)
    {
        return Answer(device);
    }

    public void AbandonLogIn(string? verificationToken, ClientDevice? device)
    {
        Answer(device);
    }

    public PlayerSession EnterAsGuest(ClientDevice? device)
    {
        return Answer(device);
    }

    private PlayerSession Answer(ClientDevice? device)
    {
        LastDevice = device;
        if (Failure is not null)
        {
            throw Failure;
        }

        return Session;
    }
}
