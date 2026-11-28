using System;
using Bastion.Client.Networking.Accounts;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeAccountClient : IAccountClient
{
    private const string SessionToken = "session-token";
    private const string Nickname = "marta_muros";

    public int LogInCount { get; private set; }

    public LoginCredentials? LastCredentials { get; private set; }

    public Exception? LogInFailure { get; set; }

    public Exception? CodeFailure { get; set; }

    public string? LastAuthenticatorCode { get; private set; }

    public LoggedInSession LogIn(LoginCredentials credentials)
    {
        LogInCount++;
        LastCredentials = credentials;
        if (LogInFailure is not null)
        {
            throw LogInFailure;
        }

        return new LoggedInSession(SessionToken, Nickname, string.Empty);
    }

    public LoggedInSession CompleteLogIn(PendingVerification pendingVerification, string authenticatorCode)
    {
        LastAuthenticatorCode = authenticatorCode;
        if (CodeFailure is not null)
        {
            throw CodeFailure;
        }

        return new LoggedInSession(SessionToken, Nickname, string.Empty);
    }

    public void AbandonLogIn(PendingVerification pendingVerification)
    {
    }
}
