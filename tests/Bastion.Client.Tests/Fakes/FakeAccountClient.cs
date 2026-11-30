using System;
using Bastion.Client.Networking.Accounts;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeAccountClient : IAccountClient
{
    private const string SessionToken = "session-token";
    private const string Nickname = "marta_muros";
    private const string GuestNickname = "Guest#3";
    private const string SpanishLanguage = "es-MX";

    public int LogInCount { get; private set; }

    public LoginCredentials? LastCredentials { get; private set; }

    public Exception? LogInFailure { get; set; }

    public Exception? CodeFailure { get; set; }

    public string? LastAuthenticatorCode { get; private set; }

    public int GuestEntryCount { get; private set; }

    public Exception? GuestEntryFailure { get; set; }

    public string GuestPreferredLanguage { get; set; } = SpanishLanguage;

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

    public LoggedInSession EnterAsGuest()
    {
        GuestEntryCount++;
        if (GuestEntryFailure is not null)
        {
            throw GuestEntryFailure;
        }

        var guestSession = new LoggedInSession(SessionToken, GuestNickname, GuestPreferredLanguage)
        {
            IsGuest = true,
        };
        return guestSession;
    }
}
