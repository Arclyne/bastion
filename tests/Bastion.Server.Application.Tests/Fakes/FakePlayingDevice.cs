using System;
using System.Collections.Generic;
using System.Linq;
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

    public Action? PlayMoved { get; set; }

    public bool IsAnotherDeviceChosen { get; set; }

    public void Connect(int accountId)
    {
        var session = new PlayerSession(FakeSessionVerifier.OnlySessionId, accountId);
        ConnectedSessions.Add(session);
    }

    public bool IsConnected(PlayerSession session)
    {
        return ConnectedSessions.Contains(session);
    }

    public bool IsPlaying(PlayerSession session)
    {
        return TakenBySessions.LastOrDefault() == session;
    }

    public bool HasPlayingDevice(int accountId)
    {
        return TakenBySessions.Exists(session => session.AccountId == accountId);
    }

    public bool HasChosenAnotherDevice(PlayerSession session)
    {
        return IsAnotherDeviceChosen;
    }

    public void MoveTo(PlayerSession session)
    {
        TakenBySessions.Add(session);
        PlayMoved?.Invoke();
    }
}
