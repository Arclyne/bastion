using System;
using Bastion.Domain.Auditing;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeLoginService : ILoginService
{
    public LoggedInPlayer PlayerAnswer { get; set; } = new(string.Empty, string.Empty, string.Empty);

    public Exception? Failure { get; set; }

    public int CallCount { get; private set; }

    public AccessAttempt ReceivedAttempt { get; private set; } = FakeConnections.NoAccessAttempt;

    public string ReceivedPassword { get; private set; } = string.Empty;

    public VerificationAnswer ReceivedAnswer { get; private set; } = new(string.Empty, string.Empty);

    public string ReceivedVerificationToken { get; private set; } = string.Empty;

    public ClientConnection ReceivedConnection { get; private set; } = FakeConnections.NoConnection;

    public DateTime ReceivedNow { get; private set; }

    public LoggedInPlayer LogIn(AccessAttempt attempt, string password)
    {
        CallCount++;
        ReceivedAttempt = attempt;
        ReceivedPassword = password;
        FakeFailure.ThrowIfSet(Failure);
        return PlayerAnswer;
    }

    public LoggedInPlayer CompleteLogIn(VerificationAnswer answer, ClientConnection connection, DateTime now)
    {
        CallCount++;
        ReceivedAnswer = answer;
        ReceivedConnection = connection;
        ReceivedNow = now;
        FakeFailure.ThrowIfSet(Failure);
        return PlayerAnswer;
    }

    public void AbandonLogIn(string verificationToken, ClientConnection connection, DateTime now)
    {
        CallCount++;
        ReceivedVerificationToken = verificationToken;
        ReceivedConnection = connection;
        ReceivedNow = now;
        FakeFailure.ThrowIfSet(Failure);
    }
}
