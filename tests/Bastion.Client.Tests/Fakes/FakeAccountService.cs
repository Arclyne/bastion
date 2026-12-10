using System;
using Bastion.Contracts.Accounts;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeAccountService : IAccountService
{
    public FakeAccountService()
    {
        SessionAnswer = new PlayerSession();
    }

    public PlayerSession SessionAnswer { get; set; }

    public Exception? Failure { get; set; }

    public PlayerCredentials? ReceivedCredentials { get; private set; }

    public AuthenticatorAnswer? ReceivedAnswer { get; private set; }

    public string? ReceivedVerificationToken { get; private set; }

    public ClientDevice? ReceivedDevice { get; private set; }

    public PlayerSession LogIn(PlayerCredentials? credentials, ClientDevice? device)
    {
        ReceivedCredentials = credentials;
        return Answer(device);
    }

    public PlayerSession CompleteLogIn(AuthenticatorAnswer? answer, ClientDevice? device)
    {
        ReceivedAnswer = answer;
        return Answer(device);
    }

    public void AbandonLogIn(string? verificationToken, ClientDevice? device)
    {
        ReceivedVerificationToken = verificationToken;
        Answer(device);
    }

    public PlayerSession EnterAsGuest(ClientDevice? device)
    {
        return Answer(device);
    }

    private PlayerSession Answer(ClientDevice? device)
    {
        ReceivedDevice = device;
        FakeFailure.ThrowIfSet(Failure);
        return SessionAnswer;
    }
}
