using System;
using System.ServiceModel;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Tests.Fakes;
using Bastion.Contracts.Accounts;
using Xunit;

namespace Bastion.Client.Tests.Accounts;

public sealed class TestAccountClient
{
    private const string SessionToken = "session-token";
    private const string GuestNickname = "Guest#3";
    private const string RegisteredNickname = "marta_muros";
    private const string DefaultLanguage = "en";
    private const string Identifier = "marta_muros";
    private const string Password = "Secret#2026";
    private const int RetryAfterMinutes = 42;

    private readonly FakeAccountService _service = new FakeAccountService();
    private readonly AccountClient _accountClient;

    public TestAccountClient()
    {
        var channel = new FakeServiceChannel<IAccountService>(_service);
        _accountClient = new AccountClient(channel);
    }

    [Fact]
    public void EnterAsGuest_GuestSession_MarksTheSessionAsGuest()
    {
        _service.Session = CreateSession(GuestNickname, isGuest: true);

        LoggedInSession session = _accountClient.EnterAsGuest();

        Assert.True(session.IsGuest);
    }

    [Fact]
    public void EnterAsGuest_GuestSession_KeepsTheGuestNickname()
    {
        _service.Session = CreateSession(GuestNickname, isGuest: true);

        LoggedInSession session = _accountClient.EnterAsGuest();

        Assert.Equal(GuestNickname, session.Nickname);
    }

    [Fact]
    public void EnterAsGuest_AnyCall_SendsTheClientDevice()
    {
        _service.Session = CreateSession(GuestNickname, isGuest: true);

        _accountClient.EnterAsGuest();

        Assert.NotNull(_service.LastDevice);
    }

    [Fact]
    public void EnterAsGuest_AddressLimitFault_ThrowsGuestEntryRejectedException()
    {
        var fault = new GuestEntryRejectedFault { RetryAfterMinutes = RetryAfterMinutes };
        _service.Failure = new FaultException<GuestEntryRejectedFault>(fault);
        Action enterAsGuest = () => _accountClient.EnterAsGuest();

        Exception? exception = Record.Exception(enterAsGuest);

        var rejected = exception as GuestEntryRejectedException;
        Assert.Equal(RetryAfterMinutes, rejected?.RetryAfterMinutes);
    }

    [Fact]
    public void LogIn_RegisteredSession_DoesNotMarkTheSessionAsGuest()
    {
        _service.Session = CreateSession(RegisteredNickname, isGuest: false);
        var credentials = new LoginCredentials(Identifier, Password);

        LoggedInSession session = _accountClient.LogIn(credentials);

        Assert.False(session.IsGuest);
    }

    private static PlayerSession CreateSession(string nickname, bool isGuest)
    {
        var session = new PlayerSession
        {
            Token = SessionToken,
            Nickname = nickname,
            PreferredLanguage = DefaultLanguage,
            IsGuest = isGuest,
        };
        return session;
    }
}
