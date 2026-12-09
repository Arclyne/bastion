using System;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeGuestEntryService : IGuestEntryService
{
    public LoggedInPlayer GuestAnswer { get; set; } = new(string.Empty, string.Empty, string.Empty);

    public Exception? Failure { get; set; }

    public ClientConnection ReceivedConnection { get; private set; } = FakeConnections.NoConnection;

    public DateTime ReceivedNow { get; private set; }

    public LoggedInPlayer EnterAsGuest(ClientConnection connection, DateTime now)
    {
        ReceivedConnection = connection;
        ReceivedNow = now;
        FakeFailure.ThrowIfSet(Failure);
        return GuestAnswer;
    }
}
