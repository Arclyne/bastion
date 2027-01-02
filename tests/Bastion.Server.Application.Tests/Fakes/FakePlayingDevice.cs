using System.Collections.Generic;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Application.Tests.Fakes;

public sealed class FakePlayingDevice : IPlayingDevice
{
    public FakePlayingDevice()
    {
        ConnectedSessions = [];
        TakenBySessions = [];
    }

    public HashSet<PlayerSession> ConnectedSessions { get; }

    public List<PlayerSession> TakenBySessions { get; }

    public void Connect(int accountId)
    {
        var session = new PlayerSession(FakeSessionVerifier.OnlySessionId, accountId);
        ConnectedSessions.Add(session);
    }

    public bool IsConnected(PlayerSession session)
    {
        return ConnectedSessions.Contains(session);
    }

    public void MoveTo(PlayerSession session)
    {
        TakenBySessions.Add(session);
    }
}
