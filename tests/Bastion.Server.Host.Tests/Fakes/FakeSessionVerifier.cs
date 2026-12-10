using System;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeSessionVerifier : ISessionVerifier
{
    private const int NoAccountId = 0;

    public ConnectedPlayer PlayerAnswer { get; set; } = new(NoAccountId, string.Empty);

    public PlayerIdentity IdentityAnswer { get; set; } = new(NoAccountId, string.Empty, string.Empty);

    public Exception? Failure { get; set; }

    public string ReceivedSessionToken { get; private set; } = string.Empty;

    public DateTime ReceivedNow { get; private set; }

    public ConnectedPlayer Verify(string sessionToken, DateTime now)
    {
        RecordRequest(sessionToken, now);
        return PlayerAnswer;
    }

    public PlayerIdentity VerifyIdentity(string sessionToken, DateTime now)
    {
        RecordRequest(sessionToken, now);
        return IdentityAnswer;
    }

    public ConnectedPlayer VerifyRegistered(string sessionToken, DateTime now)
    {
        RecordRequest(sessionToken, now);
        return PlayerAnswer;
    }

    public PlayerIdentity VerifyRegisteredIdentity(string sessionToken, DateTime now)
    {
        RecordRequest(sessionToken, now);
        return IdentityAnswer;
    }

    private void RecordRequest(string sessionToken, DateTime now)
    {
        ReceivedSessionToken = sessionToken;
        ReceivedNow = now;
        FakeFailure.ThrowIfSet(Failure);
    }
}
